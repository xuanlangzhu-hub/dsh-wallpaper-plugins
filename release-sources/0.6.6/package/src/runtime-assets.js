import { createHash, randomBytes } from 'node:crypto';
import * as nodeFs from 'node:fs';
import { dirname, join, relative, resolve } from 'node:path';

const GROUP_PATTERN = /^[a-z0-9-]+$/;
const HASH_DIR_SUFFIX = /^[a-f0-9]{16}$/;
const STALE_TEMP_AGE_MS = 5 * 60 * 1000;

function sha256(buffer) {
  return createHash('sha256').update(buffer).digest('hex');
}

function normalizeRelativeFile(relPath) {
  if (typeof relPath !== 'string' || !relPath.trim()) return null;
  const normalized = relPath.replaceAll('\\', '/').replace(/^\/+/, '');
  const parts = normalized.split('/');
  if (!parts.length || parts.some(part => !part || part === '.' || part === '..' || part.includes(':'))) {
    return null;
  }
  return normalized;
}

function collectSourceFiles(sourceRoot, explicitFiles, fs) {
  const entries = [];
  const addFile = (relPosix) => {
    const clean = normalizeRelativeFile(relPosix);
    if (!clean) throw new Error(`invalid runtime asset relative path: ${relPosix}`);
    const fullPath = resolve(sourceRoot, ...clean.split('/'));
    const relCheck = relative(sourceRoot, fullPath);
    if (!relCheck || relCheck.startsWith('..') || relCheck.includes(':')) {
      throw new Error(`runtime asset escapes source root: ${relPosix}`);
    }
    const stat = fs.lstatSync(fullPath);
    if (stat.isSymbolicLink() || !stat.isFile()) {
      throw new Error(`runtime asset is not a regular file: ${clean}`);
    }
    const data = fs.readFileSync(fullPath);
    entries.push({
      relPosix: clean,
      data,
      bytes: data.length,
      sha256: sha256(data),
    });
  };

  if (Array.isArray(explicitFiles)) {
    if (!explicitFiles.length) return [];
    const seen = new Set();
    for (const rel of explicitFiles) {
      const clean = normalizeRelativeFile(rel);
      if (!clean || seen.has(clean)) continue;
      seen.add(clean);
      addFile(clean);
    }
  } else {
    const walk = (dirPath, prefix) => {
      const items = fs.readdirSync(dirPath, { withFileTypes: true });
      items.sort((a, b) => (a.name < b.name ? -1 : a.name > b.name ? 1 : 0));
      for (const item of items) {
        if (item.isSymbolicLink()) continue;
        const childPosix = prefix ? `${prefix}/${item.name}` : item.name;
        const childPath = join(dirPath, item.name);
        if (item.isDirectory()) {
          walk(childPath, childPosix);
        } else if (item.isFile()) {
          addFile(childPosix);
        }
      }
    };
    walk(sourceRoot, '');
  }

  entries.sort((a, b) => (a.relPosix < b.relPosix ? -1 : a.relPosix > b.relPosix ? 1 : 0));
  return entries;
}

function computeGroupHash(entries) {
  const digest = createHash('sha256');
  for (const entry of entries) {
    digest.update(`${entry.relPosix}\0${entry.sha256}\n`);
  }
  return digest.digest('hex');
}

function verifyStagedDirectory(stageRootReal, targetDir, entries, fs) {
  try {
    const dirStat = fs.lstatSync(targetDir);
    if (dirStat.isSymbolicLink() || !dirStat.isDirectory()) return false;
    const targetReal = fs.realpathSync(targetDir);
    if (dirname(targetReal) !== stageRootReal) return false;
    for (const entry of entries) {
      const stagedPath = join(targetReal, ...entry.relPosix.split('/'));
      const stat = fs.lstatSync(stagedPath);
      if (stat.isSymbolicLink() || !stat.isFile() || stat.size !== entry.bytes) return false;
      if (fs.realpathSync(stagedPath) !== stagedPath) return false;
      if (sha256(fs.readFileSync(stagedPath)) !== entry.sha256) return false;
    }
    return true;
  } catch {
    return false;
  }
}

function pruneStaleGroupDirs(stageRootReal, group, activeDirName, fs, now) {
  const prefix = `${group}-`;
  const tempPrefix = `.${group}-`;
  let items;
  try {
    items = fs.readdirSync(stageRootReal, { withFileTypes: true });
  } catch {
    return;
  }
  for (const item of items) {
    if (item.isSymbolicLink() || !item.isDirectory()) continue;
    const name = item.name;
    if (name === activeDirName) continue;
    const fullPath = join(stageRootReal, name);
    if (name.startsWith(prefix) && HASH_DIR_SUFFIX.test(name.slice(prefix.length))) {
      try { fs.rmSync(fullPath, { recursive: true, force: true }); } catch { /* another process may still hold it */ }
      continue;
    }
    if (name.startsWith(tempPrefix) && name.includes('.tmp-')) {
      try {
        const stat = fs.lstatSync(fullPath);
        if (!stat.isSymbolicLink() && now() - stat.mtimeMs >= STALE_TEMP_AGE_MS) {
          fs.rmSync(fullPath, { recursive: true, force: true });
        }
      } catch { /* ignore concurrent cleanup */ }
    }
  }
}

/**
 * Mirrors packaged Windows native assets into a content-addressed per-user directory under
 * `%LOCALAPPDATA%\Whale Appearance\runtime-assets\<group>-<hash16>` so running `.exe` / `.dll`
 * image locks never block pnpm from updating or reinstalling `node_modules\dsh-whale-mist`.
 */
export function stageRuntimeAssetGroup({
  sourceDir,
  localAppData,
  group,
  files = null,
  fs = nodeFs,
  now = () => Date.now(),
  onWarn = message => console.warn(message),
} = {}) {
  try {
    if (typeof sourceDir !== 'string' || !sourceDir.trim()) return null;
    if (typeof localAppData !== 'string' || !localAppData.trim()) return null;
    if (typeof group !== 'string' || !GROUP_PATTERN.test(group)) return null;

    const sourceRoot = resolve(sourceDir);
    if (!fs.existsSync(sourceRoot)) return null;
    const sourceStat = fs.lstatSync(sourceRoot);
    if (sourceStat.isSymbolicLink() || !sourceStat.isDirectory()) return null;

    const entries = collectSourceFiles(sourceRoot, files, fs);
    if (!entries.length) return null;

    const groupHash = computeGroupHash(entries);
    const dirName = `${group}-${groupHash.slice(0, 16)}`;
    const appDir = resolve(localAppData, 'Whale Appearance');
    const stageRoot = join(appDir, 'runtime-assets');
    fs.mkdirSync(stageRoot, { recursive: true });

    const stageRootStat = fs.lstatSync(stageRoot);
    const appDirStat = fs.lstatSync(appDir);
    if (appDirStat.isSymbolicLink() || stageRootStat.isSymbolicLink() || !stageRootStat.isDirectory()) return null;
    const stageRootReal = fs.realpathSync(stageRoot);
    const targetDir = join(stageRootReal, dirName);

    if (verifyStagedDirectory(stageRootReal, targetDir, entries, fs)) {
      pruneStaleGroupDirs(stageRootReal, group, dirName, fs, now);
      return { dir: targetDir, hash: groupHash, reused: true };
    }

    const tempDir = join(stageRootReal, `.${dirName}.tmp-${process.pid}-${randomBytes(4).toString('hex')}`);
    fs.mkdirSync(tempDir, { recursive: true });
    try {
      for (const entry of entries) {
        const destPath = join(tempDir, ...entry.relPosix.split('/'));
        const destParent = dirname(destPath);
        if (destParent !== tempDir) fs.mkdirSync(destParent, { recursive: true });
        fs.writeFileSync(destPath, entry.data);
      }
      if (!verifyStagedDirectory(stageRootReal, tempDir, entries, fs)) {
        throw new Error('staged runtime asset verification failed');
      }
      try {
        fs.renameSync(tempDir, targetDir);
      } catch {
        if (verifyStagedDirectory(stageRootReal, targetDir, entries, fs)) {
          try { fs.rmSync(tempDir, { recursive: true, force: true }); } catch { /* ignore */ }
          pruneStaleGroupDirs(stageRootReal, group, dirName, fs, now);
          return { dir: targetDir, hash: groupHash, reused: true };
        }
        try { fs.rmSync(targetDir, { recursive: true, force: true }); } catch { /* ignore */ }
        fs.renameSync(tempDir, targetDir);
      }
    } catch (error) {
      try { fs.rmSync(tempDir, { recursive: true, force: true }); } catch { /* ignore */ }
      throw error;
    }

    if (!verifyStagedDirectory(stageRootReal, targetDir, entries, fs)) {
      return null;
    }
    pruneStaleGroupDirs(stageRootReal, group, dirName, fs, now);
    return { dir: targetDir, hash: groupHash, reused: false };
  } catch (error) {
    onWarn?.(`[Whale runtime assets] staging "${group}" degraded: ${error?.message ?? error}`);
    return null;
  }
}

export function runtimeAssetStagingPath(localAppData) {
  return join(resolve(localAppData, 'Whale Appearance'), 'runtime-assets');
}

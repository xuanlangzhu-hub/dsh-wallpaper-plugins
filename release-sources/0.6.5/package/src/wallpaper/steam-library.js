import {win32 as path} from 'node:path';

export const STEAM_LIBRARY_PATH = /^(?:[a-z]:[\\/][^:<>"|?*\x00-\x1f]*)?$/i;

function localPath(value) {
  const input = typeof value === 'string' ? value.trim() : '';
  if (!input || !STEAM_LIBRARY_PATH.test(input)) return '';
  return path.normalize(input);
}

export function resolveSteamLibrary(env = process.env, configuredPath = '') {
  if (typeof configuredPath === 'string' && configuredPath.trim()) return localPath(configuredPath);
  if (env.WM_STEAM_LIBRARY !== undefined) return localPath(env.WM_STEAM_LIBRARY);
  const programFiles = localPath(env['ProgramFiles(x86)'] ?? env.ProgramFiles);
  return programFiles ? path.join(programFiles, 'Steam') : '';
}

export function steamLibraryPaths(steamLibrary) {
  return {
    wallpaperLibraryRoot: steamLibrary
      ? path.join(steamLibrary, 'steamapps', 'workshop', 'content', '431960') : '',
    wallpaperEngineImage: steamLibrary
      ? path.join(steamLibrary, 'steamapps', 'common', 'wallpaper_engine', 'wallpaper64.exe') : '',
  };
}

export const {wallpaperLibraryRoot, wallpaperEngineImage} = steamLibraryPaths(resolveSteamLibrary());

export function workshopProject(id, root = wallpaperLibraryRoot) {
  return root ? path.join(root, id, 'project.json') : '';
}

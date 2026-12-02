import {execFile, spawn} from 'node:child_process';
import {randomUUID} from 'node:crypto';
import {promisify} from 'node:util';
import {validateSceneRoot} from './source-evidence.mjs';
import {validateMediaRoot} from './media-source-evidence.mjs';

const executeFile = promisify(execFile);
const launchOptions = {windowsHide:true, maxBuffer:8192};
const watchStartupStages = new Set(['entered','processVerified','rootReady']);

export function processStartTicks(value) {
  const match = typeof value === 'string' && /^(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d)(?:\.(\d{1,7}))?(?:Z|\+00:00)$/.exec(value);
  const beforeFraction = match ? Date.parse(match[1]+'Z') : NaN;
  if (!Number.isFinite(beforeFraction)) throw Error('fixed-canvas-source-time-invalid');
  return String(621355968000000000n + BigInt(beforeFraction)*10000n + BigInt((match[2] ?? '').padEnd(7,'0')));
}

function proofFailure(error, client) {
  if (error.code !== 2 && (client || error.code !== 1)) return null;
  let failure;
  try { failure = JSON.parse(error.stdout); } catch { return null; }
  let reason = null;
  if (error.code === 2) reason = failure?.error;
  else if (failure?.outcome === 'offscreen-root-profile-incomplete')
    reason = failure.reason ?? 'fixed-canvas-scene-proof-incomplete';
  if (typeof reason !== 'string' || !/^[a-zA-Z0-9-]{1,80}$/.test(reason)) return null;

  const detail = {exitCode:error.code};
  if (error.code === 1 && ['offscreen-topology','root-item','root-capture'].includes(failure?.stage))
    detail.stage = failure.stage;
  if (typeof failure?.hresult === 'string' && /^0x[0-9a-fA-F]{8}$/.test(failure.hresult))
    detail.hresult = failure.hresult;
  return {reason,detail};
}

export function createFixedCanvasNative({executable, desktopPid, desktopImage, engineImage,
  execute=executeFile, spawnProcess=spawn}) {
  async function read(args, signal, timeout) {
    signal.throwIfAborted();
    const {stdout} = await execute(executable,args,{...launchOptions,signal,timeout});
    signal.throwIfAborted();
    return JSON.parse(stdout);
  }

  return {
    async readMonitor({signal}) {
      const {monitor} = await read(['--monitor'],signal,2400);
      const {left,top,right,bottom} = monitor;
      if (![left,top,right,bottom].every(Number.isSafeInteger)) return null;
      return {left,top,width:right-left,height:bottom-top,monitorCount:1};
    },
    async proveSource({source,sourceType='scene',monitor,signal}) {
      if (!['scene','video','web'].includes(sourceType)) throw Error('fixed-canvas-type-unsupported');
      const {pid,hwnd,startUtc,location} = source;
      if (![pid,hwnd].every(value=>Number.isSafeInteger(value)&&value>0) ||
          !/^WhaleWallpaperProbe-[A-Za-z0-9-]{1,90}$/.test(location)) throw Error('fixed-canvas-source-identity-invalid');
      const runId = randomUUID();
      const startTicks = processStartTicks(startUtc);
      const identity = {runId,pid,hwnd,startTicks};
      const client = sourceType !== 'scene';
      const report = await read([client ? '--prove-client' : '--prove-source-geometry',String(pid),String(hwnd),
        engineImage,startUtc,location,runId],signal,10000).catch(error=>{
        const failure = signal.aborted ? null : proofFailure(error,client);
        if (failure) throw Object.assign(Error(failure.reason),{nativeProof:failure.detail});
        throw error;
      });
      return client ? validateMediaRoot(report,identity,monitor) : validateSceneRoot(report,identity);
    },
    watchDesktop({ownerGeneration,signal,onPacket,startupTimeoutMs=2800}) {
      signal.throwIfAborted();
      const runId = randomUUID();
      const startedAt = performance.now();
      const evidence = {deadlineMs:startupTimeoutMs};
      const nativeStageMs = {};
      const mark = key => { evidence[key] ??= Math.round(performance.now()-startedAt); };
      const child = spawnProcess(executable,
        ['--watch-dsh',String(desktopPid),desktopImage,runId,String(ownerGeneration),'--startup-evidence'],
        {windowsHide:true,stdio:['pipe','pipe','ignore']});
      let reason = null, result = null, buffer = '', heartbeat, terminator, reapDeadline;
      let finish;
      const exited = new Promise(resolve=>{finish=resolve;});
      const abort = () => requestStop('stopped');

      function requestStop(cause) {
        if (reason || result) return;
        reason = cause;
        mark('stopRequestedMs');
        clearTimeout(heartbeat);
        child.stdin?.end();
        terminator = setTimeout(() => {
          if (child.exitCode === null && child.signalCode === null) {
            try { child.kill(); } catch {}
          }
        },250);
        reapDeadline = setTimeout(()=>{
          evidence.reaped = false;
          finish({reaped:false,reason});
        },1600);
      }
      function expectPacket(timeout=2800) {
        clearTimeout(heartbeat);
        heartbeat = setTimeout(()=>requestStop('watch-timeout'),timeout);
      }

      child.once('spawn',()=>mark('spawnMs'));
      child.stdin?.on('error',()=>requestStop('watch-pipe-error'));
      child.stdout?.on('error',()=>requestStop('watch-output-error'));
      child.on('error',()=>requestStop('watch-child-error'));
      child.once('close',(exitCode,signalCode)=>{
        mark('closedMs');
        clearTimeout(heartbeat);clearTimeout(terminator);clearTimeout(reapDeadline);
        signal.removeEventListener('abort',abort);
        result = {reaped:true,reason,exitCode,signalCode};
        finish(result);
      });
      child.stdout?.setEncoding('utf8');
      child.stdout?.on('data',chunk=>{
        if (reason || result) return;
        mark('firstOutputMs');
        buffer += chunk;
        if (buffer.length > 16384) { requestStop('watch-output-limit'); return; }
        const lines = buffer.split('\n');
        buffer = lines.pop();
        for (const line of lines) {
          let packet;
          try { packet=JSON.parse(line); }
          catch { requestStop('watch-packet-invalid'); return; }
          if (packet?.ok === false && typeof packet.error === 'string' && /^[a-zA-Z0-9-]{1,80}$/.test(packet.error)) {
            requestStop(packet.error);
            return;
          }
          if (packet?.runId !== runId || packet.ownerGeneration !== ownerGeneration || packet.pid !== desktopPid) {
            requestStop('watch-identity-mismatch');
            return;
          }
          if (Object.hasOwn(packet,'startupStage')) {
            const {startupStage,elapsedMs} = packet;
            if (!watchStartupStages.has(startupStage) || !Number.isSafeInteger(elapsedMs) || elapsedMs < 0) {
              requestStop('watch-startup-stage-invalid');
              return;
            }
            mark(startupStage+'Ms');
            nativeStageMs[startupStage] ??= elapsedMs;
            // Checkpoints report progress without counting as the header or renewing the deadline.
            continue;
          }
          if (packet.header === true) mark('headerMs');
          if (packet.scope === 'fixed-canvas-surface-watch-v1') mark('firstSampleMs');
          try { onPacket(packet); }
          catch { requestStop('watch-binding-rejected'); return; }
          if (packet.terminal === true) { requestStop('watch-binding-retired'); return; }
          if (reason) return;
          expectPacket();
        }
      });
      expectPacket(startupTimeoutMs);
      signal.addEventListener('abort',abort,{once:true});
      if (signal.aborted) abort();
      return {
        exited,
        startupEvidence() { return {...evidence,nativeStageMs:{...nativeStageMs},reason,...result}; },
        async close() { requestStop('stopped'); return result ?? await exited; },
      };
    },
  };
}

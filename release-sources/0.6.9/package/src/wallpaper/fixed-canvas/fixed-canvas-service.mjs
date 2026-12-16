import {randomUUID} from 'node:crypto';
import {setTimeout as wait} from 'node:timers/promises';
import {parseAgeRatings} from '../../appearance-contract.js';
import {createManualFixedCanvas} from './manual-fixed-canvas.mjs';
import {createFixedCanvasRuntime} from './fixed-canvas-runtime.mjs';
import {createLayoutTiming} from './layout-timing.mjs';
import {createSurfaceLayout} from './live-layout/surface-layout.mjs';
import {validateSceneFrames} from './source-evidence.mjs';

const leaseMs = 10000;
const firstFrameTimeoutMs = 3500;
const watchStartupMs = 2800;
const transientWatchErrors = new Set([
  'surface-desktop-root-not-unique', 'surface-renderer-not-unique', 'surface-sample-deadline',
  'surface-child-reparented', 'surface-child-changed',
]);
const fixedCanvasTypes = ['scene','video','web'];
const geometryKeys = ['runId','pid','hwnd','startTicks','ownerGeneration','rendererHwnd','rendererThread'];
const digits = value => typeof value === 'string' && /^[1-9]\d{0,19}$/.test(value);

function playbackSource(session) {
  const {location,config,windowPid,windowStartUtc} = session.state();
  return {location,hwnd:config?.window,pid:windowPid,startUtc:windowStartUtc};
}

function send(stream, event, data) {
  if (!stream || stream.destroyed || stream.writableEnded || stream.writableLength > 32768) return false;
  try { stream.write(`event: fixed-canvas-${event}\ndata: ${JSON.stringify(data)}\n\n`);return true; }
  catch { return false; }
}

async function waitUntil(read, timeout, signal, timeoutCode='fixed-canvas-start-timeout') {
  const deadline = performance.now()+timeout;
  do {
    signal.throwIfAborted();
    const value = read();
    if (value) return value;
    await wait(25,undefined,{signal});
  } while (performance.now() < deadline);
  throw Error(timeoutCode);
}

/** One fixed playback and its layout observer, scoped to the existing main owner and source. */
export function createFixedCanvasService({wallpaper,readOwner,native,library,verifyBuiltin,now=Date.now}) {
  const runtime = createFixedCanvasRuntime({wallpaper,now});
  let active = null;
  const manual = createManualFixedCanvas({wallpaper,readOwner,
    allowSelection(settings, scene) {
      const allowedRatings = parseAgeRatings(settings?.weAgeRatings);
      if (scene === 'lucy') return allowedRatings.includes('Everyone');
      const item = library?.publicEntry(scene);
      return item?.available === true && fixedCanvasTypes.includes(item.type) && allowedRatings.includes(item.contentRating);
    },
    async verifySelection(scene, settings) {
      const selection = await library.resolveForPlayback(scene,{allowedRatings:parseAgeRatings(settings.weAgeRatings)});
      if (!fixedCanvasTypes.includes(selection.type)) throw Error('fixed-canvas-type-unsupported');
      return selection;
    },
    async readMonitor({scene,signal}) {
      const monitor = await native.readMonitor({signal});
      if (scene === 'lucy' && monitor?.width === 2560 && monitor?.height === 1440 && monitor.monitorCount === 1)
        await verifyBuiltin(signal);
      return monitor;
    },
    bindPlacement,
  });

  async function bindPlacement({owner,monitor,session,generation,signal,isCurrent}) {
    if (active) return null;
    const source = playbackSource(session);
    const sourceType = session.state().config?.fixedCanvasType ?? 'scene';
    let shape = null, sceneFrames = null;
    const timing = createLayoutTiming();
    const watchAttempts = [];
    let phase = 'sidebar-connect';
    const noteProof = (error, failure) => session.noteFixedCanvasProof?.({
      shape,error,...failure,...(sceneFrames && {sceneFrames}),get timing() { return timing.snapshot(); },
      get watchStartup() { return watchAttempts.map(attempt=>attempt.startupEvidence()); },
    });
    const stream = owner.actionsSseRes, stop = new AbortController();
    const lifetime = AbortSignal.any([signal,stop.signal]);
    const token = {nonce:randomUUID(), ownerGeneration:owner.generation};
    const slot = {owner,stream,token,sequence:0,viewport:null,pair:null};
    let watcher, lease, timer, binding, capture, report, layoutSequence=0, presented=false, stopped=false;
    const current = () => {
      if (lifetime.aborted || !isCurrent()) return false;
      const currentSource = playbackSource(session);
      return Object.entries(source).every(([key,value])=>currentSource[key] === value);
    };

    function freshFrame(notBefore = 0) {
      const frame = session.hub.latest;
      const at = now();
      if (!current() || !session.state().captureStarted || !Number.isSafeInteger(frame?.capturedAt) ||
          !Number.isSafeInteger(frame?.sequence) || frame.capturedAt < notBefore ||
          frame.capturedAt > at || at-frame.capturedAt >= 500) return null;
      return frame;
    }

    function transmit(event,data) { return send(stream,event,{...token,...data}); }
    function cancelRun(reason) { stop.abort(reason); void manual.stop(owner,generation).catch(()=>{}); }

    async function close() {
      if (!stopped) {
        stopped = true;
        stop.abort();
        clearInterval(timer);
        slot.pair?.dispose();
        lease?.dispose();
        transmit('stop',{hostGeneration:generation});
      }
      const ended = await watcher?.close();
      if (ended && !ended.reaped) throw Error('fixed-canvas-watch-close-unconfirmed');
      if (active === slot) active = null;
    }

    function publish(layout, measured) {
      if (!current() || !capture) return;
      if (!lease && layout) {
        lease = runtime.bind({...owner,expiresAt:now()+leaseMs,capture,
          calibration:{...binding,monitorPhysical:monitor,dpr:layout.dpr,clientOffsetX:0,clientOffsetY:0}});
      }
      if (!lease) return;
      // On a late heartbeat or single transient native sample blip, let the renderer keep a previously drawn picture for its short bounded grace period.
      if (!measured && (!presented || report === 'native-expired' || report === 'viewport-expired' || report === 'sample-in-future' || report === 'native-unavailable')) return;
      let geometry = null;
      if (measured) {
        const {rendererClient: bounds,windowDpi} = measured.native.geometry;
        geometry = {nativeClientPhysical:{left:bounds.left,top:bounds.top,width:bounds.right-bounds.left,
          height:bounds.bottom-bounds.top},monitorPhysical:monitor,windowDpi};
      }
      const message = {...binding,scope:'fixed-canvas-layout-watch-v1',sequence:++layoutSequence,
        sampledAt:measured?.sampledAt ?? now(),available:Boolean(geometry),geometry,
        ...(measured?.originOnly === true && {originOnly:true})};
      if (!lease.acceptLine(JSON.stringify(message))) return;
      const view = runtime.read(owner.generation,owner.instanceId);
      if (view) {
        presented = view.layout.available;
        if (!transmit('layout',{view})) cancelRun();
      }
    }

    async function startWatcher() {
      const deadline = performance.now() + watchStartupMs;
      let failure = 'watch-timeout';
      // The renderer can be replaced while DSH opens. Bind a stable header before proving the source.
      for (let attempt = 1; attempt <= 3; attempt++) {
        const startupTimeoutMs = Math.ceil(deadline - performance.now());
        if (startupTimeoutMs <= 0) break;
        let acceptHeader;
        const header = new Promise(resolve=>{acceptHeader=resolve;});
        watcher = native.watchDesktop({ownerGeneration:owner.generation,signal:lifetime,startupTimeoutMs,onPacket(packet) {
          if (!current()) return;
          if (packet.header === true && !binding && Number.isSafeInteger(packet.rendererThread) && packet.rendererThread>0 &&
              digits(packet.hwnd) && digits(packet.rendererHwnd) && packet.rendererHwnd!==packet.hwnd && digits(packet.startTicks)) {
            binding = Object.fromEntries(geometryKeys.map(key=>[key,packet[key]]));
            slot.pair = createSurfaceLayout({window:binding,owner,monitorPhysical:monitor,readOwner,publish() {},now,
              report(reason) {report=reason;},observe:publish});
            if (slot.viewport) slot.pair.updateViewport(owner,slot.viewport);
            acceptHeader();
            return;
          }
          if (!binding || !geometryKeys.every(key=>packet[key]===binding[key])) throw Error('fixed-canvas-watch-binding');
          // Keep the source lease alive while minimized. The last measured layout still expires independently.
          if (lease && !lease.renew(now()+leaseMs)) { cancelRun();return; }
          if (slot.pair.updateNative(packet)) timing.observe(packet);
        }});
        if (watcher.startupEvidence) watchAttempts.push(watcher);
        const ended = await Promise.race([header,watcher.exited]);
        lifetime.throwIfAborted();
        if (!ended) return;
        failure = ended.reason ?? 'fixed-canvas-watch-exited';
        const delay = 250*attempt;
        if (attempt === 3 || !ended.reaped || ended.exitCode !== 2 || !transientWatchErrors.has(failure) ||
            performance.now()+delay >= deadline) break;
        // Only retry a rejected startup. The prior child has exited and no layout was bound.
        watcher = null;
        await wait(delay,undefined,{signal:lifetime});
      }
      throw Error(failure);
    }

    active = slot;
    runtime.claim(owner.generation,owner.instanceId);
    try {
      if (!transmit('start',{})) throw Error('fixed-canvas-sidebar-disconnected');
      timer = setInterval(()=>{if (!lifetime.aborted && !current()) cancelRun();},100);
      // Window creation can finish before the renderer and its capture are ready.
      phase = 'first-frame';
      await waitUntil(freshFrame,firstFrameTimeoutMs,lifetime,'fixed-canvas-first-frame-timeout');
      phase = 'desktop-watch';
      await startWatcher();
      void watcher.exited.then(({reason})=>{
        if (!lifetime.aborted)
          cancelRun(Object.assign(Error(reason ?? 'fixed-canvas-watch-exited'),{fixedCanvasPhase:'desktop-watch'}));
      });
      phase = 'source-proof';
      const frames = sourceType === 'scene' ? [] : null;
      const recordFrame = () => {
        if (frames.length >= 512 || !current() || !session.state().captureStarted) return;
        const {sequence,capturedAt,width,height} = session.hub.latest;
        frames.push({sequence,capturedAt,width,height});
      };
      if (frames) session.hub.on('frame', recordFrame);
      try {
        shape = await native.proveSource({source,sourceType,monitor,signal:lifetime});
        if (frames) sceneFrames = validateSceneFrames(frames, shape);
      } finally {
        if (frames) session.hub.off('frame', recordFrame);
      }
      if (shape.captureContentPixels.width !== monitor.width || shape.captureContentPixels.height !== monitor.height)
        throw Error('fixed-canvas-source-client-size-mismatch');
      phase = 'verified-frame';
      const checkedAt = now();
      const frame = await waitUntil(()=>{
        const latest = freshFrame(checkedAt);
        if (!latest) return null;
        if (latest.width!==shape.framePixels.width || latest.height!==shape.framePixels.height) throw Error('fixed-canvas-source-frame-size-changed');
        return latest;
      },2000,lifetime);
      capture = {...shape,source,checkedAt,verified:true,hostGeneration:generation,
        frameSequence:frame.sequence,monitorPhysical:monitor};
      phase = 'present-layout';
      slot.pair?.refresh();
      await waitUntil(()=>presented,1800,lifetime);
      noteProof(null);
      return {close};
    } catch (error) {
      const failure = lifetime.aborted ? lifetime.reason : error;
      const message = failure?.message;
      const fallback = lifetime.aborted ? 'fixed-canvas-start-cancelled' : 'fixed-canvas-placement-unavailable';
      const reason = /^[a-zA-Z0-9-]{1,80}$/.test(message ?? '') ? message : fallback;
      noteProof(reason,{phase:failure?.fixedCanvasPhase ?? phase,
        ...(failure?.nativeProof && {nativeProof:failure.nativeProof})});
      // Hand the cleanup back to the manual owner, including any unconfirmed observer exit.
      return {ready:false,close};
    }
  }

  return Object.freeze({
    start: manual.start,
    stop: manual.stop,
    dispose: manual.dispose,
    acceptViewport(owner, packet) {
      const slot = active;
      if (!slot || owner !== slot.owner || owner !== readOwner() || owner.actionsSseRes !== slot.stream ||
          packet?.nonce !== slot.token.nonce || !Number.isSafeInteger(packet.sequence) ||
          packet.sequence <= slot.sequence || typeof packet.visible !== 'boolean') return false;
      slot.sequence = packet.sequence;
      slot.viewport = packet;
      if (slot.pair) slot.pair.updateViewport(owner,packet);
      return true;
    },
  });
}

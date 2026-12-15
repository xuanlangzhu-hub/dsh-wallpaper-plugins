export const sceneMonitor = Object.freeze({left: 0, top: 0, width: 2560, height: 1440, monitorCount: 1});
const need = (ok, reason) => {if (!ok) throw Error(reason);};
const same = (a, b, keys) => Boolean(a && b && keys.every(key => a[key] === b[key]));
const integer = value => Number.isSafeInteger(value) && value > 0;
function dimensions(value, expected) {
  return same(value, expected, ['width', 'height']);
}

export function validateSceneRoot(report, plan) {
  const {frame, client, rootSize, crop, geometryStartedAt, geometryFinishedAt} = report;
  const offscreen = frame && [frame.left, frame.top, frame.right, frame.bottom].every(Number.isSafeInteger) &&
    (frame.left >= sceneMonitor.width || frame.right <= 0 || frame.top >= sceneMonitor.height || frame.bottom <= 0);
  need(report.outcome === 'offscreen-root-geometry-recorded' && report.runId === plan.runId &&
    report.rootHwnd === plan.hwnd && report.pid === plan.pid && report.startTicks === plan.startTicks &&
    integer(report.childHwnd) && report.childHwnd !== report.rootHwnd &&
    report.screenPixelReads === 0 && report.imagesSaved === false &&
    offscreen && same(client,frame,['left','top','right','bottom']) &&
    frame.right - frame.left === sceneMonitor.width && frame.bottom - frame.top === sceneMonitor.height &&
    dimensions(rootSize, sceneMonitor) && dimensions(crop, sceneMonitor) && crop.x === 0 && crop.y === 0,
    'fixed-canvas-source-geometry-unverified');
  const geometrySpan = geometryFinishedAt - geometryStartedAt;
  need(integer(geometryStartedAt) && integer(geometryFinishedAt) && geometrySpan >= 2000 && geometrySpan <= 8000,
    'fixed-canvas-source-geometry-time-invalid');
  return {framePixels: {width: rootSize.width, height: rootSize.height},
    captureContentPixels: {left: crop.x, top: crop.y, width: crop.width, height: crop.height},
    geometryStartedAt, geometryFinishedAt};
}

// The live pipe already captures this exact window. The former duplicate probe
// required six frames across two seconds with no gap over 1.25 seconds.
export function validateSceneFrames(frames, {framePixels, geometryStartedAt, geometryFinishedAt}) {
  let count = 0, firstAt = 0, lastAt = 0, lastSequence = 0, maxGapMs = 0;
  for (const frame of frames) {
    const at = frame.capturedAt;
    if (!integer(at) || at < geometryStartedAt || at > geometryFinishedAt) continue;
    need(dimensions(frame, framePixels), 'fixed-canvas-source-frame-size-changed');
    need(integer(frame.sequence) && frame.sequence > lastSequence && at >= lastAt, 'fixed-canvas-scene-stream-order');
    lastSequence = frame.sequence;
    if (at === lastAt) continue;
    if (count === 0) firstAt = at;
    else maxGapMs = Math.max(maxGapMs, at - lastAt);
    lastAt = at;
    count++;
  }
  const spanMs = lastAt - firstAt;
  need(count >= 6 && spanMs >= 2000 && maxGapMs <= 1250, 'fixed-canvas-scene-stream-incomplete');
  return {count, spanMs, maxGapMs};
}

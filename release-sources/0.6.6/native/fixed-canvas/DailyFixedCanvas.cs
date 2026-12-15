using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using Windows.Graphics;

internal static class DailyFixedCanvas
{
    private const int IntervalMs = 25;
    private const int RootStartupMs = 2100;
    private const int RootPollMs = 50;
    private static readonly Box Monitor = new(0, 0, 2560, 1440);
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    [MTAThread]
    public static int Main(string[] args)
    {
        try
        {
            if (args is ["--self-test"])
            {
                Output(new { locator = SelfTests.Run(), watch = SurfaceWatch.SelfTest(),
                    proof = OffscreenEdgeTests.Run(), daily = TestSelection(), client = WallpaperClientProof.SelfTest(), nativeCalls = 0 });
                return 0;
            }
            return args switch
            {
                ["--monitor"] => ReadMonitor(),
                ["--watch-dsh", var pid, var image, var run, var generation, .. var options]
                    when options.Length == 0 || options is ["--startup-evidence"] => Watch(int.Parse(pid), image,
                        Guid.ParseExact(run, "D"), long.Parse(generation), options.Length != 0),
                ["--prove-source", var pid, var hwnd, var image, var start, var location, var run] =>
                    ProveSource(int.Parse(pid), long.Parse(hwnd), image, start, location, Guid.ParseExact(run, "D")),
                ["--prove-source-geometry", var pid, var hwnd, var image, var start, var location, var run] =>
                    ProveSource(int.Parse(pid), long.Parse(hwnd), image, start, location, Guid.ParseExact(run, "D"), geometryOnly: true),
                ["--prove-client", var pid, var hwnd, var image, var start, var location, var run] =>
                    ProveSource(int.Parse(pid), long.Parse(hwnd), image, start, location, Guid.ParseExact(run, "D"), client: true),
                _ => 2
            };
        }
        catch (Exception error)
        {
            Output(new { ok = false, error = error is InvalidOperationException ? error.Message : error.GetType().Name });
            return 2;
        }
    }

    private static void Output(object data) => Console.WriteLine(JsonSerializer.Serialize(data, Json));

    private static int ReadMonitor()
    {
        Output(new { monitor = NativeSurface.ReadPrimaryMonitor() });
        return 0;
    }

    private static int ProveSource(int pid, long hwnd, string image, string start, string location, Guid run, bool client = false, bool geometryOnly = false)
    {
        Locator.Require(DateTimeOffset.TryParse(start, CultureInfo.InvariantCulture, DateTimeStyles.None, out var created),
            "source-start-unavailable");
        Locator.Require(NativeSurface.ReadPrimaryMonitor() == Monitor, "unsupported-monitor");
        var at = DateTimeOffset.UtcNow;
        Locator.Require(run != Guid.Empty, "surface-run-required");
        var plan = new ReadPlan("fixed-canvas-surface-locator-v1", run, false, at, at.AddSeconds(10),
            client ? "we-client" : "we-scene", pid, hwnd, Ticks(created.UtcTicks), image, location);
        Locator.ValidateIdentity(plan);
        // The existing capture proof also rechecks the exact offscreen root and its child while reading.
        bool MonitorMatches() => NativeSurface.ReadPrimaryMonitor() == Monitor;
        if (client) return WallpaperClientProof.Read(plan, MonitorMatches, Output);
        if (geometryOnly) return ReadSceneGeometry(plan, MonitorMatches);
        return OffscreenEdgeProbe.Capture(plan, MonitorMatches, Output);
    }

    private static int ReadSceneGeometry(ReadPlan plan, Func<bool> monitorMatches)
    {
        const int sampleWindowMs = 2400;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        void Check()
        {
            deadline.Token.ThrowIfCancellationRequested();
            Locator.Require(monitorMatches(), "source-monitor-changed");
        }
        Snapshot baseline = NativeSurface.Read(plan, Check);
        Node ReadRenderer()
        {
            var result = Locator.Compare(plan.Target, baseline, NativeSurface.Read(plan, Check));
            Locator.Require(result.Status == "surface-candidate" && result.Candidate is not null, result.Status);
            return result.Candidate!;
        }
        Node renderer = ReadRenderer();
        var geometryStartedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var clock = Stopwatch.StartNew();
        do
        {
            int remaining = sampleWindowMs - (int)clock.ElapsedMilliseconds;
            Thread.Sleep(Math.Clamp(remaining, 1, 300));
            ReadRenderer();
        } while (clock.ElapsedMilliseconds < sampleWindowMs);
        var geometryFinishedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var frame = baseline.Frame;
        var size = new SizeInt32 { Width = frame.Right - frame.Left, Height = frame.Bottom - frame.Top };
        var content = renderer.Client;
        var rendererSize = new SizeInt32 { Width = content.Right - content.Left, Height = content.Bottom - content.Top };
        SceneCrop crop = SceneEvidence.Crop(baseline, renderer, size, rendererSize);
        Output(new { outcome = "offscreen-root-geometry-recorded", plan.RunId, plan.Pid, plan.StartTicks,
            rootHwnd = plan.Hwnd, childHwnd = renderer.Hwnd, frame, client = content,
            rootSize = new { size.Width, size.Height }, crop, geometryStartedAt, geometryFinishedAt,
            screenPixelReads = 0, imagesSaved = false });
        return 0;
    }

    private static string Ticks(long ticks) => ticks.ToString(CultureInfo.InvariantCulture);
    private static int Watch(int pid, string image, Guid runId, long ownerGeneration, bool startupEvidence)
    {
        var trace = startupEvidence ? Stopwatch.StartNew() : null;
        void Checkpoint(string stage)
        {
            if (trace is not null)
                Output(new { startupStage = stage, runId, pid, ownerGeneration, elapsedMs = trace.ElapsedMilliseconds });
        }

        Locator.Require(ownerGeneration is > 0 and <= 9007199254740991 && runId != Guid.Empty &&
            Path.IsPathFullyQualified(image) && Path.GetFileName(image).Equals("DeepSeek Harness.exe", StringComparison.OrdinalIgnoreCase),
            "surface-watch-binding");
        Checkpoint("entered");
        using var desktop = Process.GetProcessById(pid);
        using var self = Process.GetCurrentProcess();
        Locator.Require(!desktop.HasExited && desktop.SessionId == self.SessionId &&
            StringComparer.OrdinalIgnoreCase.Equals(desktop.MainModule?.FileName, image), "desktop-process-mismatch");
        Checkpoint("processVerified");

        // The owning Node process holds this pipe. Its exit ends the observer even without a signal.
        Task stop = Task.Run(Console.ReadLine);
        bool Running() => !stop.IsCompleted && !desktop.HasExited;
        var startup = Stopwatch.StartNew();
        nint root = NativeSurface.WaitForDesktopRoot(
            () => NativeSurface.FindDesktopRoot(pid),
            () => Running() && startup.ElapsedMilliseconds < RootStartupMs,
            () => stop.Wait(RootPollMs));
        if (!Running()) return 0;
        Locator.Require(root != 0, "surface-desktop-root-not-unique");
        Checkpoint("rootReady");
        var at = DateTimeOffset.UtcNow;
        string startTicks = Ticks(desktop.StartTime.ToUniversalTime().Ticks);
        var window = new ReadPlan("fixed-canvas-surface-locator-v1", runId, false, at, at.AddSeconds(10),
            "dsh", pid, (long)root, startTicks, image, null);
        Locator.ValidateIdentity(window);
        var clock = Stopwatch.StartNew();
        void Check()
        {
            Locator.Require(Running(), "surface-watch-stopped");
            Locator.Require(clock.ElapsedMilliseconds < 200, "surface-sample-deadline");
        }

        Locator.Require(NativeSurface.ReadPrimaryMonitor() == Monitor, "unsupported-monitor");
        var before = NativeSurface.Read(window, Check);
        var seed = Locator.Compare("dsh", before, NativeSurface.Read(window, Check)).Candidate
            ?? throw new InvalidOperationException("surface-renderer-not-unique");
        var plan = new WatchPlan(SurfaceWatch.Scope, window, ownerGeneration, seed.Hwnd, seed.Thread);
        string hwnd = Ticks(window.Hwnd), rendererHwnd = Ticks(seed.Hwnd);
        Output(new { header = true, runId, ownerGeneration, pid, hwnd, startTicks, rendererHwnd, rendererThread = seed.Thread });
        for (long sequence = 1; Running(); sequence++)
        {
            clock.Restart();
            long startedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            WatchSample sample;
            try
            {
                if (!NativeSurface.IsSameRoot(root, pid, before.Root.Thread)) break;
                Box firstMonitor = NativeSurface.ReadPrimaryMonitor();
                if (firstMonitor != Monitor) break;
                Snapshot first = NativeSurface.Read(window, Check);
                Snapshot last = NativeSurface.Read(window, Check);
                Box lastMonitor = NativeSurface.ReadPrimaryMonitor();
                Check();
                if (lastMonitor != Monitor) break;
                sample = SurfaceWatch.Resolve(plan, first, last, firstMonitor, lastMonitor);
            }
            catch (InvalidOperationException error)
            {
                bool terminal = error.Message is "surface-process-changed" or "surface-single-primary-monitor-required";
                sample = new(null, error.Message, terminal);
            }
            if (!Running()) break;
            Output(new { scope = SurfaceWatch.Scope, runId, pid, hwnd, startTicks, ownerGeneration, rendererHwnd,
                rendererThread = seed.Thread, sequence, startedAt, sampledAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                available = sample.Geometry is not null, sample.Geometry, sample.Terminal });
            if (sample.Terminal) break;
            // Wait on the pipe instead of sleeping through a requested stop.
            stop.Wait((int)Math.Max(1, IntervalMs - clock.ElapsedMilliseconds));
        }
        return 0;
    }

    private static int TestSelection()
    {
        nint Pick(params nint[] roots) => NativeSurface.UniqueDesktopRoot(roots);
        Locator.Require(Pick(10) == 10, "one-desktop-root");
        Locator.Require(Pick() == 0, "missing-desktop-root");
        Locator.Require(Pick(10, 11) == 0, "ambiguous-desktop-root");


        nint PickWithStyles(params (nint Hwnd, uint Style, uint ExtendedStyle)[] roots)
        {
            var candidates = new List<nint>(2);
            foreach (var candidate in roots)
            {
                if (!NativeSurface.CollectDesktopRoot(candidates, candidate.Hwnd, candidate.Style, candidate.ExtendedStyle))
                    break;
            }
            return NativeSurface.UniqueDesktopRoot(candidates);
        }

        // The December 2 window survey recorded these styles for the chat window and the tooltip.
        var main = (Hwnd: (nint)10, Style: 0x14C70000u, ExtendedStyle: 0x00200100u);
        var tooltip = (Hwnd: (nint)11, Style: 0x96000000u, ExtendedStyle: 0x08200028u);
        Locator.Require(PickWithStyles(tooltip, main) == main.Hwnd, "desktop-tooltip-root-filter");
        Locator.Require(PickWithStyles(tooltip, (12, tooltip.Style, tooltip.ExtendedStyle), main) == main.Hwnd,
            "desktop-tooltips-do-not-stop-enumeration");
        Locator.Require(PickWithStyles(tooltip) == 0, "desktop-tooltip-alone-is-not-a-root");
        Locator.Require(PickWithStyles(main, (12, tooltip.Style, main.ExtendedStyle)) == 0,
            "desktop-activating-popup-remains-ambiguous");
        Locator.Require(PickWithStyles(main, (12, main.Style, tooltip.ExtendedStyle)) == 0,
            "desktop-non-popup-remains-ambiguous");

        int elapsed = 0;
        nint Replay(Func<nint> read, Func<bool> running) =>
            NativeSurface.WaitForDesktopRoot(read, running, () => elapsed += RootPollMs);

        // The captured cold start had two matches for 1,299 ms before settling on one.
        nint root = Replay(() => elapsed < 1299 ? Pick(10, 11) : Pick(10),
            () => elapsed < RootStartupMs);
        Locator.Require(root == 10 && elapsed == 1300, "cold-desktop-root-recovers");

        elapsed = 0;
        Locator.Require(Replay(() => Pick(10), () => elapsed < RootStartupMs) == 10 && elapsed == 0,
            "ready-desktop-root-does-not-wait");

        elapsed = 0;
        Locator.Require(Replay(() => Pick(10, 11), () => elapsed < RootStartupMs) == 0 &&
            elapsed == RootStartupMs, "ambiguous-desktop-root-expires");

        elapsed = 0;
        Locator.Require(Replay(() => Pick(), () => elapsed < RootPollMs) == 0 &&
            elapsed == RootPollMs, "cancel-desktop-root-wait");
        return 12;
    }
}

internal static partial class NativeSurface
{
    internal static nint UniqueDesktopRoot(IReadOnlyList<nint> candidates) =>
        candidates.Count == 1 ? candidates[0] : 0;

    internal static nint WaitForDesktopRoot(Func<nint> find, Func<bool> running, Action wait)
    {
        while (running())
        {
            nint root = find();
            if (root != 0) return root;
            wait();
        }
        return 0;
    }

    internal static bool CollectDesktopRoot(List<nint> candidates, nint hwnd, uint style, uint extendedStyle)
    {
        const uint Popup = 0x80000000;
        const uint NoActivate = 0x08000000;
        // Chromium tooltips share the browser's PID and top-level window class.
        if ((style & Popup) == 0 || (extendedStyle & NoActivate) == 0)
            candidates.Add(hwnd);
        return candidates.Count < 2;
    }

    internal static nint FindDesktopRoot(int browserPid)
    {
        var candidates = new List<nint>(2);
        EnumWindows((hwnd, _) =>
        {
            if (GetWindowThreadProcessId(hwnd, out uint pid) != 0 && pid == browserPid && IsWindowVisible(hwnd) &&
                !IsIconic(hwnd) && GetWindow(hwnd, 4) == 0 && GetClass(hwnd) == "Chrome_WidgetWin_1" &&
                DwmCloak(hwnd, 14, out uint cloak, sizeof(uint)) == 0 && cloak == 0)
            {
                return CollectDesktopRoot(candidates, hwnd, unchecked((uint)GetWindowLong(hwnd, -16)),
                    unchecked((uint)GetWindowLong(hwnd, -20)));
            }
            return true;
        }, 0);
        return UniqueDesktopRoot(candidates);
    }

    internal static bool IsSameRoot(nint hwnd, int pid, uint thread) =>
        GetWindowThreadProcessId(hwnd, out uint currentPid) == thread && currentPid == pid && GetAncestor(hwnd, 2) == hwnd;

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumCallback callback, nint data);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint hwnd, uint command);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(nint hwnd, int index);
}

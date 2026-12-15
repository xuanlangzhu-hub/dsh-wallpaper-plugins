using System.Diagnostics;
using System.Text.Json;
using System.Threading.Channels;

internal static class CaptureVisibilityCheck
{
    public static async Task Run()
    {
        using var visibility = new CaptureVisibility();
        var input = new Commands();
        using var parent = ParentStopChannel.Start(input, onCommand: visibility.Apply);
        Check(!visibility.IsBackground, "default cadence is foreground");
        input.Send("background");
        await WaitForBackground(visibility);
        var blocked = visibility.WaitWhileBackgroundAsync(2500, parent.Token);
        Check(!blocked.IsCompleted, "background waits for its next deadline");
        var clock = Stopwatch.StartNew();
        input.Send("foreground");
        await blocked.WaitAsync(TimeSpan.FromSeconds(1));
        Check(!visibility.IsBackground && !parent.IsCancellationRequested, "foreground interrupts only the pacing wait");
        double wakeMs = clock.Elapsed.TotalMilliseconds;

        visibility.Apply("background");
        visibility.Apply("foreground");
        visibility.Apply("background");
        var afterStaleSignal = visibility.WaitWhileBackgroundAsync(100, parent.Token);
        Check(!afterStaleSignal.IsCompleted, "a previous foreground signal cannot bypass a new hidden wait");
        await afterStaleSignal.WaitAsync(TimeSpan.FromSeconds(1));
        Check(visibility.IsBackground, "the hidden deadline leaves cadence hidden");

        input.Complete();
        await CheckParentStop(eof: false);
        await CheckParentStop(eof: true);
        var normal = await Replay(30);
        var hidden = await Replay(CaptureVisibility.BackgroundFps);
        Check(hidden == 91 && normal == 480, "30-second replay counts");
        Console.WriteLine(JsonSerializer.Serialize(new {
            ok = true, wakeMs, replaySeconds = 30, offeredFps = 16,
            normalReadbacks = normal, hiddenReadbacks = hidden,
            normalEncodes = normal, hiddenEncodes = hidden
        }));
    }

    private static async Task<int> Replay(int targetFps)
    {
        const double sourcePeriodMs = 62.5;
        const int frameWorkMs = 5;
        const int durationMs = 30000;
        var tracker = new NativePacingTracker();
        double clock = 0;
        int lastSourceFrame = -1;
        int readbacks = 0;
        // A ready capture can take the latest frame already offered by the source.
        while (clock < durationMs)
        {
            var latestSourceFrame = (int)(clock / sourcePeriodMs);
            if (latestSourceFrame == lastSourceFrame)
            {
                clock = (lastSourceFrame + 1) * sourcePeriodMs;
                continue;
            }
            lastSourceFrame = latestSourceFrame;
            readbacks++;
            clock += frameWorkMs;
            await tracker.ExecutePacingWaitAsync(targetFps, frameWorkMs, () => clock, ms =>
            {
                clock += ms;
                return Task.CompletedTask;
            });
        }
        return readbacks;
    }

    private static async Task CheckParentStop(bool eof)
    {
        using var visibility = new CaptureVisibility();
        var input = new Commands();
        using var parent = ParentStopChannel.Start(input, onCommand: visibility.Apply);
        input.Send("background");
        await WaitForBackground(visibility);
        var blocked = visibility.WaitWhileBackgroundAsync(2500, parent.Token);
        if (eof) input.Complete();
        else input.Send("stop");
        try { await blocked.WaitAsync(TimeSpan.FromSeconds(1)); }
        catch (OperationCanceledException) when (parent.IsCancellationRequested) { return; }
        throw new InvalidOperationException(eof ? "EOF did not cancel pacing" : "stop did not cancel pacing");
    }

    private static async Task WaitForBackground(CaptureVisibility value)
    {
        var start = Stopwatch.StartNew();
        while (!value.IsBackground && start.ElapsedMilliseconds < 1000) await Task.Delay(5);
        Check(value.IsBackground, "the parent pipe applied its background command");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class Commands : TextReader
    {
        private readonly Channel<string> lines = Channel.CreateUnbounded<string>();
        public void Send(string value) => lines.Writer.TryWrite(value);
        public void Complete() => lines.Writer.Complete();
        public override async Task<string?> ReadLineAsync()
        {
            return await lines.Reader.WaitToReadAsync() && lines.Reader.TryRead(out var command) ? command : null;
        }
    }
}

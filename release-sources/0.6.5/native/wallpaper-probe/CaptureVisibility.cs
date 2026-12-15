using System.Diagnostics;

internal sealed class CaptureVisibility : IDisposable
{
    public const int BackgroundFps = 3;
    private readonly object gate = new();
    private readonly SemaphoreSlim resumed = new(0, 1);
    private volatile bool background;
    private bool disposed;

    public bool IsBackground => background;

    public void Apply(string command)
    {
        lock (gate)
        {
            if (disposed) return;
            if (command == "background")
            {
                background = true;
            }
            else if (command == "foreground" && background)
            {
                background = false;
                if (resumed.CurrentCount == 0) resumed.Release();
            }
        }
    }

    public async Task WaitWhileBackgroundAsync(int milliseconds, CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();
        var due = TimeSpan.FromMilliseconds(milliseconds);
        // A previous or rapidly superseded resume signal must not shorten a hidden wait.
        while (background)
        {
            var remaining = due - Stopwatch.GetElapsedTime(started);
            if (remaining <= TimeSpan.Zero || !await resumed.WaitAsync(remaining, stop).ConfigureAwait(false)) return;
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            resumed.Dispose();
        }
    }
}

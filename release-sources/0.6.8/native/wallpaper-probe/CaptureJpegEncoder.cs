using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

internal sealed class CaptureJpegEncoder : IDisposable
{
    internal const string WinRt = "winrt";
    internal const string Turbo = "turbojpeg";

    internal string Requested { get; }
    internal string Configured => native is null ? WinRt : Turbo;
    internal bool IsTurboActive => native is not null;

    private readonly bool pipe;
    private TurboJpegEncoder? native;
    private string? disabledReason;

    internal CaptureJpegEncoder(string mode, string? preference)
    {
        pipe = mode == "pipe";
        Requested = pipe && string.Equals(preference, Turbo, StringComparison.OrdinalIgnoreCase) ? Turbo : WinRt;
        if (Requested != Turbo) return;
        try
        {
            native = new TurboJpegEncoder(Path.Combine(AppContext.BaseDirectory, "turbojpeg.dll"));
        }
        catch (Exception error) when (error is DllNotFoundException or BadImageFormatException or
            EntryPointNotFoundException or InvalidOperationException)
        {
            DisableNative("load-failed", error);
        }
    }

    internal JpegFrame? TryEncodeRaw(nint sourcePointer, int width, int stride, int height, Stopwatch clock,
        CancellationToken cancellationToken, Func<bool> sourceClosed)
    {
        CheckActive(cancellationToken, sourceClosed);
        if (native is null) return null;
        try
        {
            var encoded = native.TryEncodeRaw(sourcePointer, width, stride, height, clock);
            CheckActive(cancellationToken, sourceClosed);
            if (encoded is { } image)
                return new JpegFrame(image.Bytes, image.EncodedAt, Turbo, null);
            return null;
        }
        catch (Exception error) when (error is COMException or InvalidOperationException or InvalidDataException)
        {
            DisableNative("encode-failed", error);
            CheckActive(cancellationToken, sourceClosed);
            return null;
        }
    }

    internal async Task<JpegFrame> EncodeAsync(SoftwareBitmap bitmap, int width, int height, Stopwatch clock,
        CancellationToken cancellationToken, Func<bool> sourceClosed)
    {
        CheckActive(cancellationToken, sourceClosed);
        string? fallback = disabledReason;
        if (native is not null)
        {
            (byte[] Bytes, double EncodedAt)? encoded = null;
            try
            {
                encoded = native.TryEncode(bitmap, width, height, clock);
                fallback = "unsupported-bitmap";
            }
            catch (Exception error) when (error is COMException or InvalidOperationException or InvalidDataException)
            {
                DisableNative("encode-failed", error);
                fallback = disabledReason;
            }
            CheckActive(cancellationToken, sourceClosed);
            if (encoded is { } image)
                return new JpegFrame(image.Bytes, image.EncodedAt, Turbo, null);
        }

        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, stream)
            .AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        encoder.SetSoftwareBitmap(bitmap);
        encoder.BitmapTransform.Bounds = new BitmapBounds { X = 0, Y = 0, Width = (uint)width, Height = (uint)height };
        await encoder.FlushAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        double encodedAt = clock.Elapsed.TotalMilliseconds;
        CheckActive(cancellationToken, sourceClosed);
        uint size = checked((uint)stream.Size);
        if (pipe && (size == 0 || size > FramePipe.MaxJpegBytes))
            throw new InvalidDataException("Unexpected JPEG frame size.");
        stream.Seek(0);
        using var reader = new DataReader(stream.GetInputStreamAt(0));
        if (await reader.LoadAsync(size).AsTask().WaitAsync(TimeSpan.FromSeconds(5)) != size)
            throw new InvalidDataException("Incomplete JPEG buffer.");
        var bytes = new byte[checked((int)size)];
        reader.ReadBytes(bytes);
        CheckActive(cancellationToken, sourceClosed);
        return new JpegFrame(bytes, encodedAt, WinRt, fallback);
    }

    private static void CheckActive(CancellationToken cancellationToken, Func<bool> sourceClosed)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (sourceClosed()) throw new OperationCanceledException("Capture source closed.");
    }

    private void DisableNative(string reason, Exception error)
    {
        Dispose();
        disabledReason = reason;
        ProbeJournal.Warning("Jpeg", $"TurboJPEG {reason}; using WinRT", error.Message);
    }

    public void Dispose()
    {
        native?.Dispose();
        native = null;
    }

    internal sealed record JpegFrame(byte[] Bytes, double EncodedAt, string Encoder, string? FallbackReason);
}

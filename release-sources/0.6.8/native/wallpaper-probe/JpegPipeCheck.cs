using System.Diagnostics;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.Json;
using Windows.Graphics.Imaging;

internal static class JpegPipeCheck
{
    internal static async Task RunAsync(string? check)
    {
        string mode = check == "disk" ? "disk" : "pipe";
        using var encoder = new CaptureJpegEncoder(mode, Environment.GetEnvironmentVariable("WM_WALLPAPER_JPEG"));
        using var output = Console.OpenStandardOutput();
        var clock = Stopwatch.StartNew();
        using var image = MakeBitmap(128, 96, BitmapAlphaMode.Ignore);
        if (check == "limit")
        {
            using var large = MakeBitmap(4096, 4096, BitmapAlphaMode.Ignore);
            try
            {
                await encoder.EncodeAsync(large, large.PixelWidth, large.PixelHeight, clock, CancellationToken.None, () => false);
                throw new InvalidOperationException("Oversized frame was accepted by the pipe encoder.");
            }
            catch (InvalidDataException error) when (error.Message == "Unexpected JPEG frame size.") { }
        }

        uint index = 0;
        await WriteFrame(image, 128, 96);
        if (check != "limit")
        {
            await WriteFrame(image, 115, 79);
            using var premultiplied = MakeBitmap(128, 96, BitmapAlphaMode.Premultiplied);
            await WriteFrame(premultiplied, 128, 96);
            using var wider = MakeBitmap(257, 161, BitmapAlphaMode.Ignore);
            await WriteFrame(wider, 257, 161);

            using var stop = new CancellationTokenSource();
            stop.Cancel();
            await ExpectCancelled(() => encoder.EncodeAsync(image, 128, 96, clock, stop.Token, () => false));
            int sourceChecks = 0;
            await ExpectCancelled(() => encoder.EncodeAsync(image, 128, 96, clock, CancellationToken.None,
                () => ++sourceChecks > 1));
        }

        async Task WriteFrame(SoftwareBitmap bitmap, int width, int height)
        {
            var frame = await encoder.EncodeAsync(bitmap, width, height, clock, CancellationToken.None, () => false);
            await FramePipe.Write(output, frame.Bytes, ++index, 1700000000123, width, height, CancellationToken.None);
            Console.Error.WriteLine(JsonSerializer.Serialize(new
            {
                sequence = index, width, height, encoder.Requested, frame.Encoder, frame.FallbackReason
            }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
        }
    }

    private static async Task ExpectCancelled(Func<Task> encode)
    {
        try { await encode(); }
        catch (OperationCanceledException) { return; }
        throw new InvalidOperationException("The stopped frame was encoded for publication.");
    }

    private static SoftwareBitmap MakeBitmap(int width, int height, BitmapAlphaMode alpha)
    {
        byte[] bytes = new byte[checked(width * height * 4)];
        new Random(392).NextBytes(bytes);
        for (int i = 3; i < bytes.Length; i += 4) bytes[i] = 255;
        var image = new SoftwareBitmap(BitmapPixelFormat.Bgra8, width, height, alpha);
        image.CopyFromBuffer(bytes.AsBuffer());
        return image;
    }
}

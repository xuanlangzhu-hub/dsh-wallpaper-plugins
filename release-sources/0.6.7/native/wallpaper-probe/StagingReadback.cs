using System.Diagnostics;
using System.Runtime.InteropServices;
using Result = SharpGen.Runtime.Result;
using System.Runtime.InteropServices.WindowsRuntime;
using Vortice.Direct3D11;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using WinRT;

// Isolated alternative to SoftwareBitmap.CreateCopyFromSurfaceAsync for a controlled comparison.
sealed class StagingReadback : IDisposable
{
    ID3D11Texture2D? staging;
    byte[] pixels = [];

    public static string DescribeDevice(IDirect3DDevice device)
    {
        var access = device.As<IDirect3DDxgiInterfaceAccess>();
        var iid = typeof(ID3D11Device).GUID;
        Marshal.ThrowExceptionForHR(access.GetInterface(ref iid, out var pointer));
        using var d3d = new ID3D11Device(pointer);
        using var dxgi = d3d.QueryInterface<Vortice.DXGI.IDXGIDevice>();
        using var adapter = dxgi.GetAdapter();
        return System.Text.Json.JsonSerializer.Serialize(new { adapter = adapter.Description.Description,
            luid = adapter.Description.Luid.ToString(), vendorId = adapter.Description.VendorId });
    }

    // The private trial is selected for an entire pipe capture, before the first frame.
    public static string ResolveMode(string captureMode, string? requested) => captureMode switch
    {
        "frames" => "none",
        "staging" => "staging",
        "pipe" when requested == "software-bitmap" => "software-bitmap",
        "pipe" when requested == "staging" => "staging-bounded",
        "pipe" when requested == "staging-direct" => "staging-direct",
        "pipe" => "staging-direct",
        _ => "software-bitmap",
    };

    public async ValueTask<(CaptureJpegEncoder.JpegFrame? Frame, double CopiedAt, int Width, int Height)> EncodeDirectBoundedAsync(
        IDirect3DSurface surface, int maxWidth, int maxHeight, CaptureJpegEncoder jpeg,
        NativePacingDelay delay, Stopwatch clock, Func<bool> targetClosed, CancellationToken stop)
    {
        CheckCaptureActive(targetClosed, stop);
        var access = surface.As<IDirect3DDxgiInterfaceAccess>();
        var iid = typeof(ID3D11Texture2D).GUID;
        Marshal.ThrowExceptionForHR(access.GetInterface(ref iid, out var pointer));
        using var texture = new ID3D11Texture2D(pointer);
        using var device = texture.Device;
        using var context = device.ImmediateContext;
        var desc = texture.Description;
        if (staging is null || staging.Description.Width != desc.Width || staging.Description.Height != desc.Height)
        {
            staging?.Dispose();
            desc.Usage = ResourceUsage.Staging;
            desc.BindFlags = BindFlags.None;
            desc.CPUAccessFlags = CpuAccessFlags.Read;
            desc.MiscFlags = ResourceOptionFlags.None;
            staging = device.CreateTexture2D(desc);
        }
        var destination = staging;
        context.CopyResource(destination, texture);
        var mapped = await WaitForMapAsync(
            () =>
            {
                var result = context.Map(destination, 0, MapMode.Read,
                    Vortice.Direct3D11.MapFlags.DoNotWait, out var data);
                return (result, data);
            }, context.Flush, delay, targetClosed, stop, TimeSpan.FromSeconds(5));
        double copiedAt = clock.Elapsed.TotalMilliseconds;
        int w = Math.Min(maxWidth, checked((int)desc.Width));
        int h = Math.Min(maxHeight, checked((int)desc.Height));
        try
        {
            CheckCaptureActive(targetClosed, stop);
            var encoded = jpeg.TryEncodeRaw(mapped.DataPointer, w, checked((int)mapped.RowPitch), h, clock, stop, targetClosed);
            return (encoded, copiedAt, w, h);
        }
        finally
        {
            context.Unmap(destination, 0);
        }
    }

    public SoftwareBitmap Copy(IDirect3DSurface surface) =>
        CopyCoreAsync(surface, null, null, default).GetAwaiter().GetResult();

    public ValueTask<SoftwareBitmap> CopyBoundedAsync(IDirect3DSurface surface,
        NativePacingDelay delay, Func<bool> targetClosed, CancellationToken stop) =>
        CopyCoreAsync(surface, delay, targetClosed, stop);

    private async ValueTask<SoftwareBitmap> CopyCoreAsync(IDirect3DSurface surface,
        NativePacingDelay? delay, Func<bool>? targetClosed, CancellationToken stop)
    {
        CheckCaptureActive(targetClosed, stop);
        var access = surface.As<IDirect3DDxgiInterfaceAccess>();
        var iid = typeof(ID3D11Texture2D).GUID;
        Marshal.ThrowExceptionForHR(access.GetInterface(ref iid, out var pointer));
        using var texture = new ID3D11Texture2D(pointer);
        using var device = texture.Device;
        using var context = device.ImmediateContext;
        var desc = texture.Description;
        if (staging is null || staging.Description.Width != desc.Width || staging.Description.Height != desc.Height)
        {
            staging?.Dispose();
            desc.Usage = ResourceUsage.Staging;
            desc.BindFlags = BindFlags.None;
            desc.CPUAccessFlags = CpuAccessFlags.Read;
            desc.MiscFlags = ResourceOptionFlags.None;
            staging = device.CreateTexture2D(desc);
            pixels = new byte[checked((int)(desc.Width * desc.Height * 4))];
        }
        var destination = staging;
        context.CopyResource(destination, texture);
        var mapped = delay is null
            ? context.Map(destination, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None)
            : await WaitForMapAsync(
                () =>
                {
                    var result = context.Map(destination, 0, MapMode.Read,
                        Vortice.Direct3D11.MapFlags.DoNotWait, out var data);
                    return (result, data);
                }, context.Flush, delay, targetClosed, stop, TimeSpan.FromSeconds(5));
        try
        {
            CheckCaptureActive(targetClosed, stop);
            int rowBytes = checked((int)desc.Width * 4);
            for (int row = 0; row < desc.Height; row++)
                Marshal.Copy(mapped.DataPointer + checked(row * (int)mapped.RowPitch), pixels, row * rowBytes, rowBytes);
        }
        finally { context.Unmap(destination, 0); }
        return SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(), BitmapPixelFormat.Bgra8,
            checked((int)desc.Width), checked((int)desc.Height), BitmapAlphaMode.Ignore);
    }

    internal const int StillDrawing = unchecked((int)0x887A000A);

    internal static async ValueTask<MappedSubresource> WaitForMapAsync(
        Func<(Result Status, MappedSubresource Data)> map, Action submit, NativePacingDelay delay,
        Func<bool>? targetClosed, CancellationToken stop, TimeSpan budget)
    {
        long started = Stopwatch.GetTimestamp();
        bool submitted = false;
        while (true)
        {
            CheckCaptureActive(targetClosed, stop);
            if (Stopwatch.GetElapsedTime(started) >= budget)
                throw new TimeoutException("Staging texture readback exceeded its wait budget");

            var (status, data) = map();
            if (status.Success) return data;
            if (status.Code != StillDrawing) status.CheckError();
            if (!submitted)
            {
                // Send this copy once if the GPU still owns it when first queried.
                submit();
                submitted = true;
            }
            await delay.DelayAsync(1, stop).ConfigureAwait(false);
        }
    }

    private static void CheckCaptureActive(Func<bool>? targetClosed, CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();
        if (targetClosed?.Invoke() == true) throw new OperationCanceledException("Capture source closed");
    }

    public void Dispose() => staging?.Dispose();

    [ComImport, Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDirect3DDxgiInterfaceAccess
    {
        [PreserveSig] int GetInterface(ref Guid iid, out nint pointer);
    }
}

using System.Runtime.InteropServices;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using WinRT;

// ABI pinned to the bundled libjpeg-turbo 3.1.4.1 build.
internal sealed unsafe class TurboJpegEncoder : IDisposable
{
    private const int Compress = 0;
    private const int Bgrx = 3;
    private const int Subsample420 = 2;
    private enum Setting { NoRealloc = 2, Quality = 3, Subsample = 4, FastDct = 10, Optimize = 11 }
    private static readonly Guid MemoryBufferAccessId = new("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D");

    private readonly delegate* unmanaged[Cdecl]<nint, void> destroy;
    private readonly delegate* unmanaged[Cdecl]<nint, int, int, int> set;
    private readonly delegate* unmanaged[Cdecl]<nint, nint> error;
    private readonly delegate* unmanaged[Cdecl]<int, int, int, nuint> bufferSize;
    private readonly delegate* unmanaged[Cdecl]<nuint, nint> alloc;
    private readonly delegate* unmanaged[Cdecl]<nint, void> free;
    private readonly delegate* unmanaged[Cdecl]<nint, byte*, int, int, int, int, nint*, nuint*, int> compress;

    private nint module;
    private nint instance;
    private nint output;
    private nuint capacity;

    internal TurboJpegEncoder(string libraryPath)
    {
        module = NativeLibrary.Load(libraryPath, typeof(TurboJpegEncoder).Assembly,
            DllImportSearchPath.UseDllDirectoryForDependencies | DllImportSearchPath.System32);
        try
        {
            var init = (delegate* unmanaged[Cdecl]<int, nint>)Export("tj3Init");
            destroy = (delegate* unmanaged[Cdecl]<nint, void>)Export("tj3Destroy");
            set = (delegate* unmanaged[Cdecl]<nint, int, int, int>)Export("tj3Set");
            error = (delegate* unmanaged[Cdecl]<nint, nint>)Export("tj3GetErrorStr");
            bufferSize = (delegate* unmanaged[Cdecl]<int, int, int, nuint>)Export("tj3JPEGBufSize");
            alloc = (delegate* unmanaged[Cdecl]<nuint, nint>)Export("tj3Alloc");
            free = (delegate* unmanaged[Cdecl]<nint, void>)Export("tj3Free");
            compress = (delegate* unmanaged[Cdecl]<nint, byte*, int, int, int, int, nint*, nuint*, int>)Export("tj3Compress8");
            instance = init(Compress);
            if (instance == 0) throw MakeError("tj3Init");
            Set(Setting.Quality, ResolveQuality());
            Set(Setting.Subsample, Subsample420);
            Set(Setting.NoRealloc, 1);
            Set(Setting.FastDct, 1);
            Set(Setting.Optimize, 0);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private static int ResolveQuality()
    {
        var raw = Environment.GetEnvironmentVariable("WM_WALLPAPER_JPEG_QUALITY");
        if (int.TryParse(raw, out var q) && q >= 60 && q <= 95) return q;
        return 85;
    }

    internal (byte[] Bytes, double EncodedAt)? TryEncodeRaw(
        nint sourcePointer, int width, int stride, int height, System.Diagnostics.Stopwatch clock)
    {
        ObjectDisposedException.ThrowIf(instance == 0, this);
        if (sourcePointer == 0 || width <= 0 || height <= 0 || stride < width * 4)
            return null;

        PrepareOutput(width, height);
        nint destination = output;
        nuint written = capacity;
        if (compress(instance, (byte*)sourcePointer, width, stride, height, Bgrx,
            &destination, &written) != 0)
            throw MakeError("tj3Compress8");
        double encodedAt = clock.Elapsed.TotalMilliseconds;
        if (destination != output || written == 0 || written > capacity)
            throw new InvalidDataException("Unexpected TurboJPEG output buffer.");
        return (new ReadOnlySpan<byte>((void*)destination, checked((int)written)).ToArray(), encodedAt);
    }

    internal (byte[] Bytes, double EncodedAt)? TryEncode(
        SoftwareBitmap bitmap, int width, int height, System.Diagnostics.Stopwatch clock)
    {
        ObjectDisposedException.ThrowIf(instance == 0, this);
        if (bitmap.BitmapPixelFormat != BitmapPixelFormat.Bgra8 || bitmap.BitmapAlphaMode != BitmapAlphaMode.Ignore)
            return null;

        using var bitmapLock = bitmap.LockBuffer(BitmapBufferAccessMode.Read);
        var plane = bitmapLock.GetPlaneDescription(0);
        if (width <= 0 || height <= 0 || width > plane.Width || height > plane.Height ||
            plane.Stride < width * 4L || plane.StartIndex < 0)
            return null;

        using var reference = bitmapLock.CreateReference();
        using var inspectable = MarshalInterface<IMemoryBufferReference>.CreateMarshaler(reference);
        var id = MemoryBufferAccessId;
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(inspectable!.ThisPtr, in id, out nint access));
        try
        {
            var getBuffer = (delegate* unmanaged[Stdcall]<nint, byte**, uint*, int>)(*(nint**)access)[3];
            byte* source = null;
            uint sourceSize = 0;
            Marshal.ThrowExceptionForHR(getBuffer(access, &source, &sourceSize));
            long end = plane.StartIndex + (height - 1L) * plane.Stride + width * 4L;
            if (source == null || end > sourceSize) return null;

            PrepareOutput(width, height);
            nint destination = output;
            nuint written = capacity;
            if (compress(instance, source + plane.StartIndex, width, plane.Stride, height, Bgrx,
                &destination, &written) != 0)
                throw MakeError("tj3Compress8");
            double encodedAt = clock.Elapsed.TotalMilliseconds;
            if (destination != output || written == 0 || written > capacity)
                throw new InvalidDataException("Unexpected TurboJPEG output buffer.");
            return (new ReadOnlySpan<byte>((void*)destination, checked((int)written)).ToArray(), encodedAt);
        }
        finally
        {
            Marshal.Release(access);
        }
    }

    private void PrepareOutput(int width, int height)
    {
        nuint required = bufferSize(width, height, Subsample420);
        if (required == 0) throw MakeError("tj3JPEGBufSize");
        // tj3Compress8 honors the supplied capacity with NOREALLOC. The pipe
        // cannot publish a larger JPEG, so an overflow uses the existing encoder.
        required = Math.Min(required, (nuint)FramePipe.MaxJpegBytes);
        if (required <= capacity) return;
        nint buffer = alloc(required);
        if (buffer == 0) throw MakeError("tj3Alloc");
        if (output != 0) free(output);
        output = buffer;
        capacity = required;
    }

    private nint Export(string symbol) => NativeLibrary.GetExport(module, symbol);

    private void Set(Setting setting, int value)
    {
        if (set(instance, (int)setting, value) != 0) throw MakeError(setting.ToString());
    }

    private InvalidOperationException MakeError(string operation) =>
        new($"{operation}: {Marshal.PtrToStringUTF8(error(instance))}");

    public void Dispose()
    {
        if (output != 0) free(output);
        if (instance != 0) destroy(instance);
        if (module != 0) NativeLibrary.Free(module);
        output = instance = module = 0;
        capacity = 0;
    }
}

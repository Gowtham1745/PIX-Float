using System.Runtime.InteropServices;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using LibVLCSharp.Shared;

namespace PIX.Float.Desktop;

// VLC decodes into memory and Avalonia draws the picture. There is no separate native
// video window, so fade and subtitles can be drawn on top on every operating system.
internal sealed class VideoSurface : IDisposable
{
    private const uint MaxWidth = 1920;   // larger videos are scaled down to limit CPU use

    private readonly Image _image;
    private readonly object _gate = new();
    private IntPtr _buffer;
    private int _width, _height, _pitch;
    private byte[] _staging = [];
    private WriteableBitmap? _bitmap;
    private bool _pending;

    // VLC keeps only native pointers to these, so they must stay referenced
    private readonly MediaPlayer.LibVLCVideoFormatCb _format;
    private readonly MediaPlayer.LibVLCVideoCleanupCb _cleanup;
    private readonly MediaPlayer.LibVLCVideoLockCb _lock;
    private readonly MediaPlayer.LibVLCVideoUnlockCb _unlock;
    private readonly MediaPlayer.LibVLCVideoDisplayCb _display;

    public int Frames { get; private set; }
    public bool HasColour { get; private set; }

    public VideoSurface(Image image)
    {
        _image = image;
        _format = Format;
        _cleanup = (ref IntPtr _) => Free();
        _lock = Lock;
        _unlock = (_, _, _) => Monitor.Exit(_gate);
        _display = (_, _) => Display();
    }

    public void Attach(MediaPlayer player)
    {
        player.SetVideoFormatCallbacks(_format, _cleanup);
        player.SetVideoCallbacks(_lock, _unlock, _display);
    }

    public void Clear()
    {
        _image.Source = null;
        _bitmap?.Dispose();
        _bitmap = null;
    }

    public void Dispose()
    {
        Clear();
        Free();
    }

    private uint Format(ref IntPtr opaque, IntPtr chroma, ref uint width, ref uint height, ref uint pitches, ref uint lines)
    {
        if (width > MaxWidth)
        {
            height = height * MaxWidth / width;
            width = MaxWidth;
        }
        Marshal.Copy(Encoding.ASCII.GetBytes("RV32"), 0, chroma, 4);   // 32-bit BGRA
        pitches = width * 4;
        lines = height;

        lock (_gate)
        {
            Free();
            _width = (int)width;
            _height = (int)height;
            _pitch = (int)pitches;
            _buffer = Marshal.AllocHGlobal(_pitch * _height);
        }
        return 1;
    }

    // The gate stays held until VLC calls unlock, so the UI never reads a half-written frame
    private IntPtr Lock(IntPtr opaque, IntPtr planes)
    {
        Monitor.Enter(_gate);
        Marshal.WriteIntPtr(planes, _buffer);
        return IntPtr.Zero;
    }

    private void Display()
    {
        lock (_gate)
        {
            if (_pending) return;
            _pending = true;
        }
        Dispatcher.UIThread.Post(Draw, DispatcherPriority.Render);
    }

    private void Draw()
    {
        lock (_gate)
        {
            _pending = false;
            if (_buffer == IntPtr.Zero) return;

            var size = new PixelSize(_width, _height);
            if (_bitmap == null || _bitmap.PixelSize != size)
            {
                _bitmap?.Dispose();
                _bitmap = new WriteableBitmap(size, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
                _staging = new byte[_pitch * _height];
            }

            Marshal.Copy(_buffer, _staging, 0, _staging.Length);
        }

        using (var frame = _bitmap.Lock())
        {
            for (var y = 0; y < _bitmap.PixelSize.Height; y++)
                Marshal.Copy(_staging, y * _bitmap.PixelSize.Width * 4, frame.Address + y * frame.RowBytes, _bitmap.PixelSize.Width * 4);
        }

        Frames++;
        if (!HasColour) HasColour = _staging.Where((_, i) => i % 4 != 3).Any(b => b > 64);
        _image.Source = _bitmap;
        _image.InvalidateVisual();
    }

    private void Free()
    {
        lock (_gate)
        {
            if (_buffer != IntPtr.Zero) Marshal.FreeHGlobal(_buffer);
            _buffer = IntPtr.Zero;
        }
    }
}

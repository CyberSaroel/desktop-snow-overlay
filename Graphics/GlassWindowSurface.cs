using Vortice.Direct2D1;
using Vortice.DirectComposition;
using Vortice.DXGI;
using Vortice.DCommon;

namespace DesktopSnowOverlay.Graphics;

/// <summary>
/// Поверхность окна настроек: собственный композиционный swap chain,
/// визуальное дерево DirectComposition и отдельный контекст Direct2D.
/// Не использует D3D11-ресурсы совместно с оверлеем.
/// </summary>
internal sealed class GlassWindowSurface : IDisposable
{
    private readonly GraphicsDevice _graphics;
    private bool _disposed;

    private IDXGISwapChain1? _swapChain;
    private IDCompositionTarget? _target;
    private IDCompositionVisual? _visual;
    private ID2D1DeviceContext? _context;
    private ID2D1Bitmap1? _targetBitmap;

    public GlassWindowSurface(GraphicsDevice graphics)
    {
        _graphics = graphics;
    }

    /// <summary>Контекст Direct2D поверхности (создаётся вместе с окном).</summary>
    public ID2D1DeviceContext Context => _context!;

    /// <summary>Ширина буфера в пикселях.</summary>
    public uint BufferWidth { get; private set; }

    /// <summary>Высота буфера в пикселях.</summary>
    public uint BufferHeight { get; private set; }

    /// <summary>Создаёт поверхность для указанного окна.</summary>
    public void Create(nint hwnd, int width, int height)
    {
        DisposeResources();

        BufferWidth = (uint)Math.Max(1, width);
        BufferHeight = (uint)Math.Max(1, height);

        var description = new SwapChainDescription1
        {
            Width = BufferWidth,
            Height = BufferHeight,
            Format = Format.B8G8R8A8_UNorm,
            Stereo = false,
            SampleDescription = new SampleDescription(1, 0),
            BufferUsage = Usage.RenderTargetOutput,
            BufferCount = 2,
            Scaling = Scaling.Stretch,
            SwapEffect = SwapEffect.FlipSequential,
            AlphaMode = Vortice.DXGI.AlphaMode.Premultiplied,
            Flags = SwapChainFlags.None,
        };

        _swapChain = _graphics.Factory.CreateSwapChainForComposition(_graphics.Device, description, null);

        _graphics.CompositionDevice.CreateTargetForHwnd(hwnd, true, out _target).CheckError();
        _visual = _graphics.CompositionDevice.CreateVisual();
        _visual.SetContent(_swapChain).CheckError();
        _target.SetRoot(_visual).CheckError();
        _graphics.CompositionDevice.Commit().CheckError();

        // Отдельный контекст: оверлей и окно настроек не должны делить target.
        _context = _graphics.D2DDevice.CreateDeviceContext(DeviceContextOptions.None);
        _context.SetDpi(96f, 96f);

        IDXGISurface surface = _swapChain.GetBuffer<IDXGISurface>(0);
        var properties = new BitmapProperties1(
            new PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
            96f,
            96f,
            BitmapOptions.Target | BitmapOptions.CannotDraw);

        _targetBitmap = _context.CreateBitmapFromDxgiSurface(surface, properties);
        _context.Target = _targetBitmap;
    }

    /// <summary>Изменяет размер буферов.</summary>
    public void Resize(int width, int height)
    {
        if (_swapChain is null)
        {
            return;
        }

        uint newWidth = (uint)Math.Max(1, width);
        uint newHeight = (uint)Math.Max(1, height);

        if (newWidth == BufferWidth && newHeight == BufferHeight)
        {
            return;
        }

        _swapChain.ResizeBuffers(2, newWidth, newHeight, Format.B8G8R8A8_UNorm, SwapChainFlags.None).CheckError();

        BufferWidth = newWidth;
        BufferHeight = newHeight;

        _targetBitmap?.Dispose();
        IDXGISurface surface = _swapChain.GetBuffer<IDXGISurface>(0);
        var properties = new BitmapProperties1(
            new PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
            96f,
            96f,
            BitmapOptions.Target | BitmapOptions.CannotDraw);

        _targetBitmap = _context!.CreateBitmapFromDxgiSurface(surface, properties);
        _context.Target = _targetBitmap;
    }

    /// <summary>Выводит кадр.</summary>
    public void Present()
    {
        _swapChain?.Present(0, PresentFlags.None).CheckError();
    }

    private void DisposeResources()
    {
        _targetBitmap?.Dispose();
        _targetBitmap = null;

        _context?.Dispose();
        _context = null;

        _target?.Dispose();
        _target = null;

        _visual?.Dispose();
        _visual = null;

        _swapChain?.Dispose();
        _swapChain = null;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        DisposeResources();
    }
}

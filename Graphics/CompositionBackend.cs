using SharpGen.Runtime;
using Vortice.DirectComposition;
using Vortice.DXGI;
using DesktopSnowOverlay.Platform;

namespace DesktopSnowOverlay.Graphics;

/// <summary>
/// Композиционный swap chain (DXGI) и визуальное дерево DirectComposition.
/// Отвечает за создание цели для HWND, привязку swap chain и вывод кадра.
/// </summary>
internal sealed class CompositionBackend : IDisposable
{
    private readonly GraphicsDevice _graphics;
    private bool _disposed;

    private IDXGISwapChain1 _swapChain = null!;
    private IDCompositionTarget _target = null!;
    private IDCompositionVisual _visual = null!;

    public CompositionBackend(GraphicsDevice graphics)
    {
        _graphics = graphics;
    }

    /// <summary>Ширина swap chain в пикселях.</summary>
    public uint BufferWidth { get; private set; }

    /// <summary>Высота swap chain в пикселях.</summary>
    public uint BufferHeight { get; private set; }

    /// <summary>Текущий swap chain.</summary>
    public IDXGISwapChain1 SwapChain => _swapChain;

    /// <summary>Создаёт (или пересоздаёт) swap chain и визуальное дерево.</summary>
    public void CreateForWindow(nint hwnd, int width, int height)
    {
        DisposeSwapChain();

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

        _swapChain = _graphics.Factory.CreateSwapChainForComposition(_graphics.Device, description, null!);

        Result targetResult = _graphics.CompositionDevice.CreateTargetForHwnd(hwnd, true, out _target);
        Diagnostics.Log($"CreateTargetForHwnd(0x{hwnd:X}) -> HRESULT=0x{targetResult.Code:X8} success={targetResult.Success} desc={targetResult.Description}");
        targetResult.CheckError();

        _visual = _graphics.CompositionDevice.CreateVisual();

        Result setContentResult = _visual.SetContent(_swapChain);
        Diagnostics.Log($"SetContent(swapChain) -> HRESULT=0x{setContentResult.Code:X8} success={setContentResult.Success}");
        setContentResult.CheckError();

        Result setRootResult = _target.SetRoot(_visual);
        Diagnostics.Log($"SetRoot(visual) -> HRESULT=0x{setRootResult.Code:X8} success={setRootResult.Success}");
        setRootResult.CheckError();

        Result commitResult = _graphics.CompositionDevice.Commit();
        Diagnostics.Log($"CompositionDevice.Commit() -> HRESULT=0x{commitResult.Code:X8} success={commitResult.Success}");
        commitResult.CheckError();
    }

    /// <summary>Меняет размер буферов swap chain.</summary>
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
    }

    /// <summary>Выводит кадр на экран.</summary>
    public void Present()
    {
        _swapChain?.Present(0, PresentFlags.None).CheckError();
    }

    private void DisposeSwapChain()
    {
        if (_target is not null)
        {
            _target.Dispose();
            _target = null!;
        }

        if (_visual is not null)
        {
            _visual.Dispose();
            _visual = null!;
        }

        if (_swapChain is not null)
        {
            _swapChain.Dispose();
            _swapChain = null!;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        DisposeSwapChain();
    }
}

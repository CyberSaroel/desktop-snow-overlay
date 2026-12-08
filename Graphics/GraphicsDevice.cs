using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DirectWrite;
using Vortice.DXGI;
using SharpGen.Runtime;

namespace DesktopSnowOverlay.Graphics;

/// <summary>
/// Общий графический контекст приложения: D3D11 device, DXGI factory,
/// Direct2D device/context и DirectComposition device.
/// </summary>
internal sealed class GraphicsDevice : IDisposable
{
    private bool _disposed;

    public ID3D11Device Device { get; private set; } = null!;

    public ID3D11DeviceContext ImmediateContext { get; private set; } = null!;

    public IDXGIFactory2 Factory { get; private set; } = null!;

    public ID2D1Factory1 D2DFactory { get; private set; } = null!;

    public ID2D1Device D2DDevice { get; private set; } = null!;

    public ID2D1DeviceContext D2DContext { get; private set; } = null!;

    public IDCompositionDevice CompositionDevice { get; private set; } = null!;

    public IDWriteFactory WriteFactory { get; private set; } = null!;

    /// <summary>Создаёт графический контекст. Бросает исключение при неудаче.</summary>
    public static GraphicsDevice Create()
    {
        var graphics = new GraphicsDevice();
        try
        {
            graphics.Initialize();
            return graphics;
        }
        catch
        {
            graphics.Dispose();
            throw;
        }
    }

    private void Initialize()
    {
        Factory = DXGI.CreateDXGIFactory2<IDXGIFactory2>(false);

        // Только аппаратный адаптер: WARP не поддерживает композиционный swap chain.
        Result result = D3D11.D3D11CreateDevice(
            nint.Zero,
            DriverType.Hardware,
            DeviceCreationFlags.BgraSupport,
            null!,
            out ID3D11Device device,
            out ID3D11DeviceContext context);

        result.CheckError();

        Device = device;
        ImmediateContext = context;

        IDXGIDevice dxgiDevice = Device.QueryInterface<IDXGIDevice>();

        D2DFactory = D2D1.D2D1CreateFactory<ID2D1Factory1>(Vortice.Direct2D1.FactoryType.SingleThreaded, DebugLevel.None);
        D2DDevice = D2DFactory.CreateDevice(dxgiDevice);
        D2DContext = D2DDevice.CreateDeviceContext(DeviceContextOptions.None);
        D2DContext.SetDpi(96f, 96f);

        CompositionDevice = DComp.DCompositionCreateDevice<IDCompositionDevice>(dxgiDevice);
        WriteFactory = DWrite.DWriteCreateFactory<IDWriteFactory>(Vortice.DirectWrite.FactoryType.Shared);
    }

    /// <summary>Пересоздаёт D2D-ресурсы после потери устройства.</summary>
    public void RecreateDirect2D()
    {
        D2DContext?.Dispose();
        D2DDevice?.Dispose();

        D2DDevice = D2DFactory.CreateDevice(Device.QueryInterface<IDXGIDevice>());
        D2DContext = D2DDevice.CreateDeviceContext(DeviceContextOptions.None);
        D2DContext.SetDpi(96f, 96f);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        D2DContext?.Dispose();
        D2DDevice?.Dispose();
        D2DFactory?.Dispose();
        CompositionDevice?.Dispose();
        WriteFactory?.Dispose();
        ImmediateContext?.Dispose();
        Device?.Dispose();
        Factory?.Dispose();
    }
}

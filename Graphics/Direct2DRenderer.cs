using Vortice.Direct2D1;
using Vortice.DXGI;
using Vortice.DCommon;
using Color4 = Vortice.Mathematics.Color4;

namespace DesktopSnowOverlay.Graphics;

/// <summary>
/// Рендерер Direct2D поверх композиционного swap chain.
/// Ведёт целевую <see cref="ID2D1Bitmap1"/>, отвечает за очистку кадра,
/// преобразование координат и вызов <see cref="ID2D1DeviceContext.EndDraw"/>.
/// </summary>
internal sealed class Direct2DRenderer : IDisposable
{
    private readonly GraphicsDevice _graphics;
    private readonly CompositionBackend _composition;
    private bool _disposed;

    private ID2D1Bitmap1 _targetBitmap = null!;

    public Direct2DRenderer(GraphicsDevice graphics, CompositionBackend composition)
    {
        _graphics = graphics;
        _composition = composition;
    }

    /// <summary>Логическая ширина поверхности (DIP).</summary>
    public float LogicalWidth { get; private set; } = 1f;

    /// <summary>Логическая высота поверхности (DIP).</summary>
    public float LogicalHeight { get; private set; } = 1f;

    /// <summary>Пересоздаёт привязку к back buffer.</summary>
    public void RecreateTarget()
    {
        if (_targetBitmap is not null)
        {
            _targetBitmap.Dispose();
            _targetBitmap = null!;
        }

        IDXGISurface surface = _composition.SwapChain.GetBuffer<IDXGISurface>(0);

        var properties = new BitmapProperties1(
            new PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
            96f,
            96f,
            BitmapOptions.Target | BitmapOptions.CannotDraw);

        _targetBitmap = _graphics.D2DContext.CreateBitmapFromDxgiSurface(surface, properties);
        _graphics.D2DContext.Target = _targetBitmap;
    }

    /// <summary>
    /// Настраивает логическое разрешение и масштаб преобразования так,
    /// чтобы эффекты рисовали в DIP, а содержимое растягивалось в буфер.
    /// </summary>
    public void SetLogicalResolution(float logicalWidth, float logicalHeight)
    {
        LogicalWidth = Math.Max(1f, logicalWidth);
        LogicalHeight = Math.Max(1f, logicalHeight);

        _graphics.D2DContext.SetDpi(96f, 96f);

        float scaleX = _composition.BufferWidth / LogicalWidth;
        float scaleY = _composition.BufferHeight / LogicalHeight;

        // D2D использует векторы-строки, System.Numerics — векторы-столбцы,
        // поэтому масштаб задаётся явно через диагональные элементы.
        System.Numerics.Matrix3x2 transform = System.Numerics.Matrix3x2.CreateScale(scaleX, scaleY);
        _graphics.D2DContext.Transform = transform;
    }

    /// <summary>Начинает кадр (очистка прозрачным цветом).</summary>
    public void BeginFrame()
    {
        ID2D1DeviceContext dc = _graphics.D2DContext;
        dc.BeginDraw();
        dc.Clear(new Color4(0f, 0f, 0f, 0f));
    }

    /// <summary>Завершает кадр.</summary>
    public void EndFrame()
    {
        _graphics.D2DContext.EndDraw().CheckError();
        _composition.Present();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        _targetBitmap?.Dispose();
        _targetBitmap = null!;
    }
}

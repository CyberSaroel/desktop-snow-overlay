using Vortice.Direct2D1;

namespace DesktopSnowOverlay.Core;

/// <summary>
/// Контекст, передаваемый эффектам: логические размеры окна, DPI,
/// контекст Direct2D для рисования и путь к каталогу ресурсов.
/// </summary>
internal sealed class EffectContext
{
    public EffectContext(ID2D1DeviceContext deviceContext, string assetsDirectory)
    {
        DeviceContext = deviceContext;
        AssetsDirectory = assetsDirectory;
    }

    /// <summary>Контекст Direct2D активного окна.</summary>
    public ID2D1DeviceContext DeviceContext { get; }

    /// <summary>Каталог с дополнительными ресурсами (%AppData%\DesktopSnowOverlay\Assets).</summary>
    public string AssetsDirectory { get; }

    /// <summary>Логическая ширина окна в DIP.</summary>
    public float LogicalWidth { get; set; }

    /// <summary>Логическая высота окна в DIP.</summary>
    public float LogicalHeight { get; set; }

    /// <summary>Горизонтальный DPI.</summary>
    public float DpiX { get; set; } = 96f;

    /// <summary>Вертикальный DPI.</summary>
    public float DpiY { get; set; } = 96f;

    /// <summary>Коэффициент перевода DIP в пиксели по горизонтали.</summary>
    public float PixelsPerDipX => DpiX / 96f;

    /// <summary>Коэффициент перевода DIP в пиксели по вертикали.</summary>
    public float PixelsPerDipY => DpiY / 96f;
}

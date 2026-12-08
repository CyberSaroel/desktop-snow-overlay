namespace DesktopSnowOverlay.Core;

/// <summary>
/// Параметры одного кадра: разница времён и признак первого кадра
/// (после паузы/возобновления дельту нельзя применять как обычно).
/// </summary>
internal readonly struct FrameTime
{
    public FrameTime(double deltaMs, bool isFirstFrame)
    {
        DeltaMs = deltaMs;
        IsFirstFrame = isFirstFrame;
    }

    /// <summary>Длительность кадра в миллисекундах.</summary>
    public double DeltaMs { get; }

    /// <summary>Длительность кадра в секундах.</summary>
    public double DeltaSeconds => DeltaMs / 1000.0;

    /// <summary>Первый каджр после запуска/возобновления — дельта не применяется.</summary>
    public bool IsFirstFrame { get; }
}

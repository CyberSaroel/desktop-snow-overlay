using Vortice.Direct2D1;

namespace DesktopSnowOverlay.Core;

/// <summary>
/// Визуальный эффект, отрисовываемый поверх рабочего стола.
/// Реализации не должны создавать аллокации в кадре.
/// </summary>
internal interface IVisualEffect : IDisposable
{
    /// <summary>Идентификатор эффекта.</summary>
    string Id { get; }

    /// <summary>Отображаемое имя эффекта.</summary>
    string DisplayName { get; }

    /// <summary>Порядок отрисовки: чем больше значение, тем позже рисуется.</summary>
    int ZOrder { get; }

    /// <summary>Признак активности эффекта.</summary>
    bool IsEnabled { get; set; }

    /// <summary>Первичная инициализация (ресурсы, brushes, шрифты).</summary>
    void Initialize(EffectContext context);

    /// <summary>Вызывается после пересоздания D3D/D2D-объектов (device lost).</summary>
    void OnDeviceRecreated(EffectContext context);

    /// <summary>Изменение логических размеров окна.</summary>
    void Resize(EffectContext context, float width, float height);

    /// <summary>Обновление состояния эффекта.</summary>
    void Update(in FrameTime frameTime, EffectContext context);

    /// <summary>Отрисовка эффекта в переданный контекст.</summary>
    void Render(ID2D1DeviceContext dc, EffectContext context);

    /// <summary>Приостановка эффекта (блокировка сессии, сон системы).</summary>
    void Suspend();

    /// <summary>Возобновление эффекта.</summary>
    void Resume();
}

using Vortice.Direct2D1;

namespace DesktopSnowOverlay.Core;

/// <summary>
/// Хранит зарегистрированные эффекты, сортирует их по <see cref="IVisualEffect.ZOrder"/>
/// и выполняет циклы Update/Render без аллокаций.
/// </summary>
internal sealed class EffectManager : IDisposable
{
    private readonly List<IVisualEffect> _effects = new();
    private bool _disposed;

    /// <summary>Зарегистрированные эффекты в порядке отрисовки.</summary>
    public IReadOnlyList<IVisualEffect> Effects => _effects;

    /// <summary>Регистрирует эффект и вызывает <see cref="IVisualEffect.Initialize"/>.</summary>
    public void Register(IVisualEffect effect, EffectContext context)
    {
        ArgumentNullException.ThrowIfNull(effect);

        effect.Initialize(context);
        _effects.Add(effect);
        SortByZOrder();
    }

    /// <summary>Сообщает эффектам о пересоздании графических ресурсов.</summary>
    public void NotifyDeviceRecreated(EffectContext context)
    {
        for (int i = 0; i < _effects.Count; i++)
        {
            _effects[i].OnDeviceRecreated(context);
        }
    }

    /// <summary>Сообщает эффектам об изменении размеров окна.</summary>
    public void Resize(EffectContext context, float width, float height)
    {
        for (int i = 0; i < _effects.Count; i++)
        {
            _effects[i].Resize(context, width, height);
        }
    }

    /// <summary>Обновляет все включённые эффекты.</summary>
    public void Update(in FrameTime frameTime, EffectContext context)
    {
        for (int i = 0; i < _effects.Count; i++)
        {
            IVisualEffect effect = _effects[i];
            if (effect.IsEnabled)
            {
                effect.Update(in frameTime, context);
            }
        }
    }

    /// <summary>Отрисовывает все включённые эффекты.</summary>
    public void Render(ID2D1DeviceContext dc, EffectContext context)
    {
        for (int i = 0; i < _effects.Count; i++)
        {
            IVisualEffect effect = _effects[i];
            if (effect.IsEnabled)
            {
                effect.Render(dc, context);
            }
        }
    }

    /// <summary>Приостанавливает все эффекты.</summary>
    public void SuspendAll()
    {
        for (int i = 0; i < _effects.Count; i++)
        {
            _effects[i].Suspend();
        }
    }

    /// <summary>Возобновляет все эффекты.</summary>
    public void ResumeAll()
    {
        for (int i = 0; i < _effects.Count; i++)
        {
            _effects[i].Resume();
        }
    }

    private void SortByZOrder()
    {
        // Сортировка выполняется редко (только при регистрации), поэтому
        // затраты на временные структуры не важны.
        _effects.Sort(static (a, b) => a.ZOrder.CompareTo(b.ZOrder));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        for (int i = 0; i < _effects.Count; i++)
        {
            _effects[i].Dispose();
        }

        _effects.Clear();
    }
}

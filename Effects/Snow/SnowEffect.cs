using DesktopSnowOverlay.Core;
using Vortice.Direct2D1;
using Color4 = Vortice.Mathematics.Color4;
using Vector2 = System.Numerics.Vector2;

namespace DesktopSnowOverlay.Effects.Snow;

/// <summary>
/// Падающий снег — порт эталонного поведения из sources/src/snow.js.
/// Поведение снежинок (радиус, скорость, дрейф, фаза, амплитуда, прозрачность)
/// полностью соответствует оригиналу.
/// </summary>
internal sealed class SnowEffect : IVisualEffect
{
    private const int MAX_PARTICLES = 1000;

    private readonly Snowflake[] _flakes = new Snowflake[MAX_PARTICLES];
    private ID2D1SolidColorBrush? _brush;
    private float _width = 1f;
    private float _height = 1f;
    private int _activeCount;
    private int _densityPercent = 100;
    private int _speedPercent = 100;
    private bool _suspended;

    /// <summary>Плотность снега в процентах (10..500).</summary>
    public int DensityPercent
    {
        get => _densityPercent;
        set
        {
            _densityPercent = Math.Clamp(value, 10, 500);
            RecalculateCount();
        }
    }

    /// <summary>Скорость снега в процентах (10..500).</summary>
    public int SpeedPercent
    {
        get => _speedPercent;
        set => _speedPercent = Math.Clamp(value, 10, 500);
    }

    public string Id => "snow";

    public string DisplayName => "Снег";

    public int ZOrder => 0;

    public bool IsEnabled { get; set; } = true;

    /// <summary>Базовое количество снежинок для текущей ширины окна.</summary>
    public int BaseCount => Math.Min(90, Math.Max(30, (int)Math.Floor(_width / 14.0)));

    /// <summary>Действующее количество снежинок с учётом плотности.</summary>
    public int ActiveCount => _activeCount;

    public void Initialize(EffectContext context)
    {
        _brush = context.DeviceContext.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f), null);
        Resize(context, context.LogicalWidth, context.LogicalHeight);
    }

    public void OnDeviceRecreated(EffectContext context)
    {
        _brush?.Dispose();
        _brush = context.DeviceContext.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f), null);
    }

    public void Resize(EffectContext context, float width, float height)
    {
        _width = Math.Max(1f, width);
        _height = Math.Max(1f, height);

        RecalculateCount();
        RespawnAll();
    }

    public void Update(in FrameTime frameTime, EffectContext context)
    {
        if (_suspended)
        {
            return;
        }

        float delta = frameTime.IsFirstFrame ? 1.0f : (float)Math.Min(frameTime.DeltaMs / 16.67, 3.0);
        float speedMultiplier = _speedPercent / 100f;

        for (int i = 0; i < _activeCount; i++)
        {
            ref Snowflake flake = ref _flakes[i];

            flake.Y += flake.Speed * speedMultiplier * delta;
            flake.Phase += 0.01f * delta;
            flake.X += (flake.Drift + MathF.Sin(flake.Phase) * flake.Sway) * delta;

            if (flake.X < -10f)
            {
                flake.X = _width + 10f;
            }
            else if (flake.X > _width + 10f)
            {
                flake.X = -10f;
            }

            if (flake.Y > _height + 10f)
            {
                _flakes[i] = CreateFlake(spawnAnywhere: false);
            }
        }
    }

    public void Render(ID2D1DeviceContext dc, EffectContext context)
    {
        if (_brush is null)
        {
            return;
        }

        for (int i = 0; i < _activeCount; i++)
        {
            ref Snowflake flake = ref _flakes[i];

            _brush.Opacity = flake.Opacity;
            dc.FillEllipse(
                new Ellipse(new Vector2(flake.X, flake.Y), flake.Radius, flake.Radius),
                _brush);
        }
    }

    public void Suspend()
    {
        _suspended = true;
    }

    public void Resume()
    {
        _suspended = false;
        RespawnAll();
    }

    public void Dispose()
    {
        _brush?.Dispose();
        _brush = null;
    }

    private void RecalculateCount()
    {
        float densityMultiplier = _densityPercent / 100f;
        _activeCount = Math.Clamp((int)Math.Round(BaseCount * densityMultiplier), 1, MAX_PARTICLES);
    }

    private void RespawnAll()
    {
        RecalculateCount();

        for (int i = 0; i < _activeCount; i++)
        {
            _flakes[i] = CreateFlake(spawnAnywhere: true);
        }
    }

    private Snowflake CreateFlake(bool spawnAnywhere)
    {
        return new Snowflake
        {
            X = RandomBetween(0f, _width),
            Y = spawnAnywhere ? RandomBetween(-40f, _height) : RandomBetween(-_height, -10f),
            Radius = RandomBetween(1.2f, 3.4f),
            Speed = RandomBetween(0.9f, 2.6f),
            Drift = RandomBetween(-0.35f, 0.35f),
            Phase = RandomBetween(0f, MathF.PI * 2f),
            Sway = RandomBetween(0.2f, 0.9f),
            Opacity = RandomBetween(0.45f, 0.95f),
        };
    }

    private static float RandomBetween(float min, float max)
    {
        return min + ((float)Random.Shared.NextDouble() * (max - min));
    }

    /// <summary>Состояние одной снежинки.</summary>
    private struct Snowflake
    {
        public float X;
        public float Y;
        public float Radius;
        public float Speed;
        public float Drift;
        public float Phase;
        public float Sway;
        public float Opacity;
    }
}

using System.Globalization;
using System.Runtime.InteropServices;
using DesktopSnowOverlay.Graphics;
using DesktopSnowOverlay.Services;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Color4 = Vortice.Mathematics.Color4;
using MathRect = Vortice.Mathematics.Rect;

namespace DesktopSnowOverlay.Platform;

/// <summary>
/// Окно настроек: нативное окно со собственной поверхностью DirectComposition.
/// Интерфейс рисуется средствами Direct2D/DirectWrite; ползунки, переключатели
/// и списки реализованы вручную (без WinForms/WinUI и comctl32 TrackBar).
/// </summary>
internal sealed class SettingsWindow : IDisposable
{
    private const string ClassName = "DesktopSnowOverlaySettings";

    private const int Width = 560;
    private const int Height = 520;

    private static readonly WindowProc WindowProcedure = OnWindowMessage;

    // Окно настроек существует в единственном экземпляре: оконная процедура
    // должна быть статической, поэтому ссылка хранится в статическом поле.
    private static SettingsWindow? _current;

    private readonly GraphicsDevice _graphics;
    private readonly SettingsStore _settings;
    private readonly nint _instance;
    private readonly GlassWindowSurface _surface;
    private bool _disposed;

    private IDWriteTextFormat? _titleFormat;
    private IDWriteTextFormat? _sectionFormat;
    private IDWriteTextFormat? _bodyFormat;
    private IDWriteTextFormat? _valueFormat;
    private ID2D1SolidColorBrush? _backgroundBrush;
    private ID2D1SolidColorBrush? _textBrush;
    private ID2D1SolidColorBrush? _accentBrush;
    private ID2D1SolidColorBrush? _trackBrush;

    private bool _dragging;
    private int _dragSlider = -1;

    private static readonly Dictionary<string, string> _hotkeys = new(StringComparer.OrdinalIgnoreCase);

    public SettingsWindow(GraphicsDevice graphics, SettingsStore settings)
    {
        _graphics = graphics;
        _settings = settings;
        _instance = NativeMethods.GetModuleHandle(null!);
        _surface = new GlassWindowSurface(graphics);
        _current = this;

        var windowClass = new WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(WindowProcedure),
            hInstance = _instance,
            lpszClassName = Marshal.StringToHGlobalUni(ClassName),
        };

        if (NativeMethods.RegisterClassEx(ref windowClass) == 0)
        {
            throw new InvalidOperationException("Не удалось зарегистрировать класс окна настроек.");
        }

        // Прямой вывод DirectComposition несовместим с WS_EX_LAYERED:
        // layered-окно рисуется через UpdateLayeredWindow и затирает
        // композиционный swap chain. Используем WS_EX_NOREDIRECTIONBITMAP.
        Handle = NativeMethods.CreateWindowEx(
            NativeMethods.WS_EX_NOREDIRECTIONBITMAP | NativeMethods.WS_EX_APPWINDOW,
            ClassName,
            "DesktopSnowOverlay — настройки",
            unchecked((int)(NativeMethods.WS_POPUP | NativeMethods.WS_CAPTION | NativeMethods.WS_SYSMENU)),
            0,
            0,
            Width,
            Height,
            nint.Zero,
            nint.Zero,
            _instance,
            nint.Zero);

        if (Handle == nint.Zero)
        {
            throw new InvalidOperationException("Не удалось создать окно настроек.");
        }

        _surface.Create(Handle, Width, Height);
        CreateResources();
        CenterOnPrimaryMonitor();
    }

    /// <summary>Дескриптор окна.</summary>
    public nint Handle { get; }

    /// <summary>Событие: параметры изменились и требуют сохранения.</summary>
    public Action? SettingsChanged;

    /// <summary>Событие: окно закрыто пользователем.</summary>
    public Action? Closed;

    /// <summary>Базовое количество снежинок (для текущей ширины окна оверлея).</summary>
    public int BaseCount { get; set; } = 90;

    /// <summary>Действующее количество снежинок.</summary>
    public int ActiveCount { get; set; } = 90;

    /// <summary>Показывает окно и перерисовывает содержимое.</summary>
    public void Show()
    {
        NativeMethods.SetWindowPos(
            Handle,
            NativeMethods.HWND_TOPMOST,
            0,
            0,
            0,
            0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);

        NativeMethods.ShowWindow(Handle, NativeMethods.SW_SHOWNOACTIVATE);
        NativeMethods.SetForegroundWindow(Handle);
        Render();
    }

    /// <summary>
    /// Возвращает окно настроек поверх оверлея со снегом, не активируя его.
    /// Вызывается после подъёма оверлея (ShowOverlay), который иначе
    /// оказывается выше окна настроек, т.к. оба окна topmost.
    /// </summary>
    public void RaiseAboveOverlay()
    {
        if (!NativeMethods.IsWindowVisible(Handle))
        {
            return;
        }

        NativeMethods.SetWindowPos(
            Handle,
            NativeMethods.HWND_TOPMOST,
            0,
            0,
            0,
            0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
    }

    /// <summary>Скрывает окно.</summary>
    public void Hide()
    {
        NativeMethods.ShowWindow(Handle, NativeMethods.SW_HIDE);
    }

    /// <summary>Обновляет список горячих клавиш, отображаемых в окне.</summary>
    public void SetHotkeys(IDictionary<string, string> hotkeys)
    {
        _hotkeys.Clear();
        foreach (KeyValuePair<string, string> pair in hotkeys)
        {
            _hotkeys[pair.Key] = pair.Value;
        }
    }

    /// <summary>Перерисовывает содержимое окна.</summary>
    public void Render()
    {
        ID2D1DeviceContext dc = _surface.Context;

        dc.BeginDraw();
        dc.Clear(new Color4(0f, 0f, 0f, 0f));

        // Полупрозрачная подложка со скруглением.
        dc.FillRoundedRectangle(
            new RoundedRectangle(new System.Drawing.RectangleF(0f, 0f, Width, Height), 14f, 14f),
            _backgroundBrush!);

        float y = 24f;

        DrawText(dc, "DesktopSnowOverlay", _titleFormat!, _textBrush!, 24f, y, Width - 48f, 24f);
        y += 40f;

        DrawText(dc, "Плотность снега", _sectionFormat!, _textBrush!, 24f, y, 300f, 20f);
        DrawText(dc, _settings.DensityPercent.ToString(CultureInfo.InvariantCulture) + "%", _valueFormat!, _accentBrush!, Width - 140f, y - 8f, 116f, 28f);
        y += 30f;

        DrawSlider(dc, 0, 24f, y, Width - 48f);
        y += 42f;

        DrawText(
            dc,
            string.Format(CultureInfo.InvariantCulture, "При {0} базовых снежинках используется {1} снежинок.", BaseCount, ActiveCount),
            _bodyFormat!,
            _textBrush!,
            24f,
            y,
            Width - 48f,
            18f);
        y += 30f;

        DrawText(dc, "Скорость падения", _sectionFormat!, _textBrush!, 24f, y, 300f, 20f);
        DrawText(dc, _settings.SpeedPercent.ToString(CultureInfo.InvariantCulture) + "%", _valueFormat!, _accentBrush!, Width - 140f, y - 8f, 116f, 28f);
        y += 30f;

        DrawSlider(dc, 1, 24f, y, Width - 48f);
        y += 46f;

        DrawText(dc, "Частота кадров", _sectionFormat!, _textBrush!, 24f, y, 300f, 20f);
        DrawText(dc, _settings.TargetFPS == 60 ? "60 FPS" : "30 FPS", _valueFormat!, _accentBrush!, Width - 140f, y - 8f, 116f, 28f);
        y += 34f;

        DrawOption(dc, 2, 24f, y, "30 FPS", _settings.TargetFPS == 30);
        DrawOption(dc, 3, 150f, y, "60 FPS", _settings.TargetFPS == 60);
        y += 42f;

        DrawText(dc, "Разрешение анимации", _sectionFormat!, _textBrush!, 24f, y, 300f, 20f);
        DrawText(dc, ResolutionLabel(_settings.RenderResolution), _bodyFormat!, _accentBrush!, Width - 220f, y, 196f, 20f);
        y += 30f;

        DrawOption(dc, 4, 24f, y, "Авто (экран)", _settings.RenderResolution == "Auto");
        DrawOption(dc, 5, 170f, y, "1920×1080", _settings.RenderResolution == "1920x1080");
        DrawOption(dc, 6, 320f, y, "1366×768", _settings.RenderResolution == "1366x768");
        y += 40f;

        DrawText(
            dc,
            "Горячие клавиши: " + DescribeHotkey("ToggleSnow") + " — вкл/выкл снег, "
                + DescribeHotkey("ToggleSettings") + " — настройки.",
            _bodyFormat!,
            _textBrush!,
            24f,
            y,
            Width - 48f,
            36f);
        y += 44f;

        DrawText(dc, "Закрыть", _sectionFormat!, _textBrush!, 24f, Height - 56f, 120f, 24f);

        dc.EndDraw().CheckError();
        _surface.Present();
    }

    private static string ResolutionLabel(string value)
    {
        return value == "Auto" ? "Авто (экран)" : value.Replace('x', '×');
    }

    private static string DescribeHotkey(string action)
    {
        return _hotkeys.TryGetValue(action, out string? binding) ? binding : "не назначено";
    }

    private void DrawText(
        ID2D1DeviceContext dc,
        string text,
        IDWriteTextFormat format,
        ID2D1Brush brush,
        float x,
        float y,
        float width,
        float height)
    {
        dc.DrawText(text, format, new MathRect(x, y, width, height), brush);
    }

    private void DrawSlider(ID2D1DeviceContext dc, int index, float x, float y, float width)
    {
        const float TrackHeight = 6f;
        const float ThumbRadius = 9f;

        float centerY = y + TrackHeight;

        dc.FillRoundedRectangle(
            new RoundedRectangle(new System.Drawing.RectangleF(x, y, width, TrackHeight), TrackHeight / 2f, TrackHeight / 2f),
            _trackBrush!);

        float value = index == 0 ? _settings.DensityPercent : _settings.SpeedPercent;
        float ratio = (value - 10f) / 490f;
        float knobX = x + (width * Math.Clamp(ratio, 0f, 1f));

        dc.FillRoundedRectangle(
            new RoundedRectangle(
                new System.Drawing.RectangleF(x, y, Math.Max(TrackHeight, knobX - x), TrackHeight),
                TrackHeight / 2f,
                TrackHeight / 2f),
            _accentBrush!);

        dc.FillEllipse(
            new Ellipse(new System.Numerics.Vector2(knobX, centerY), ThumbRadius, ThumbRadius),
            _accentBrush!);
    }

    private void DrawOption(ID2D1DeviceContext dc, int index, float x, float y, string label, bool selected)
    {
        const float Size = 18f;

        if (selected)
        {
            dc.FillRoundedRectangle(
                new RoundedRectangle(new System.Drawing.RectangleF(x, y, Size, Size), 4f, 4f),
                _accentBrush!);
        }
        else
        {
            dc.DrawRoundedRectangle(
                new RoundedRectangle(new System.Drawing.RectangleF(x, y, Size, Size), 4f, 4f),
                _trackBrush!,
                1.5f);
        }

        DrawText(dc, label, _bodyFormat!, _textBrush!, x + Size + 8f, y + 1f, 140f, 20f);
    }

    private void CreateResources()
    {
        IDWriteFactory writeFactory = _graphics.WriteFactory;

        _titleFormat = CreateTextFormat(writeFactory, FontWeight.SemiBold, 16f);
        _sectionFormat = CreateTextFormat(writeFactory, FontWeight.SemiBold, 14f);
        _bodyFormat = CreateTextFormat(writeFactory, FontWeight.Normal, 12f);
        _valueFormat = CreateTextFormat(writeFactory, FontWeight.Bold, 20f);

        ID2D1DeviceContext dc = _surface.Context;

        _backgroundBrush = dc.CreateSolidColorBrush(new Color4(0.16f, 0.17f, 0.19f, 0.96f), null);
        _textBrush = dc.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 0.92f), null);
        _accentBrush = dc.CreateSolidColorBrush(new Color4(0.45f, 0.72f, 1f, 0.95f), null);
        _trackBrush = dc.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 0.18f), null);
    }

    private static IDWriteTextFormat CreateTextFormat(IDWriteFactory factory, FontWeight weight, float size)
    {
        IDWriteTextFormat format = factory.CreateTextFormat(
            "Segoe UI",
            weight,
            FontStyle.Normal,
            FontStretch.Normal,
            size);

        format.TextAlignment = TextAlignment.Leading;
        format.ParagraphAlignment = ParagraphAlignment.Near;
        format.WordWrapping = WordWrapping.Wrap;

        return format;
    }

    private void CenterOnPrimaryMonitor()
    {
        const int SM_CXSCREEN = 0;
        const int SM_CYSCREEN = 1;

        int screenWidth = NativeMethods.GetSystemMetrics(SM_CXSCREEN);
        int screenHeight = NativeMethods.GetSystemMetrics(SM_CYSCREEN);

        NativeMethods.SetWindowPos(
            Handle,
            NativeMethods.HWND_TOPMOST,
            (screenWidth - Width) / 2,
            (screenHeight - Height) / 2,
            Width,
            Height,
            NativeMethods.SWP_NOACTIVATE);
    }

    /// <summary>Обрабатывает нажатие кнопки мыши.</summary>
    private void OnMouseDown(int x, int y)
    {
        if (IsInSlider(0, x, y))
        {
            _dragging = true;
            _dragSlider = 0;
            UpdateSlider(0, x);
            return;
        }

        if (IsInSlider(1, x, y))
        {
            _dragging = true;
            _dragSlider = 1;
            UpdateSlider(1, x);
            return;
        }

        if (IsInOption(2, x, y))
        {
            _settings.TargetFPS = 30;
            SettingsChanged?.Invoke();
            Render();
            return;
        }

        if (IsInOption(3, x, y))
        {
            _settings.TargetFPS = 60;
            SettingsChanged?.Invoke();
            Render();
            return;
        }

        if (IsInOption(4, x, y))
        {
            _settings.RenderResolution = "Auto";
            SettingsChanged?.Invoke();
            Render();
            return;
        }

        if (IsInOption(5, x, y))
        {
            _settings.RenderResolution = "1920x1080";
            SettingsChanged?.Invoke();
            Render();
            return;
        }

        if (IsInOption(6, x, y))
        {
            _settings.RenderResolution = "1366x768";
            SettingsChanged?.Invoke();
            Render();
            return;
        }

        if (x >= 24f && x <= 144f && y >= Height - 60f && y <= Height - 32f)
        {
            NativeMethods.ShowWindow(Handle, NativeMethods.SW_HIDE);
            Closed?.Invoke();
        }
    }

    private void OnMouseMove(int x)
    {
        if (_dragging)
        {
            UpdateSlider(_dragSlider, x);
        }
    }

    private void OnMouseUp()
    {
        if (_dragging)
        {
            _dragging = false;
            _dragSlider = -1;
            SettingsChanged?.Invoke();
            Render();
        }
    }

    private void UpdateSlider(int index, int x)
    {
        const float Left = 24f;
        float width = Width - 48f;

        float ratio = Math.Clamp((x - Left) / width, 0f, 1f);
        int value = (int)Math.Round(10f + (ratio * 490f));
        value = (int)Math.Round(value / 5f) * 5;
        value = Math.Clamp(value, 10, 500);

        if (index == 0)
        {
            _settings.DensityPercent = value;
        }
        else
        {
            _settings.SpeedPercent = value;
        }

        Render();
    }

    private bool IsInSlider(int index, float x, float y)
    {
        float top = index == 0 ? 106f : 232f;
        return x >= 24f && x <= Width - 24f && y >= top - 12f && y <= top + 18f;
    }

    private bool IsInOption(int index, float x, float y)
    {
        (float X, float Y) origin = index switch
        {
            2 => (24f, 332f),
            3 => (150f, 332f),
            4 => (24f, 406f),
            5 => (170f, 406f),
            6 => (320f, 406f),
            _ => (0f, 0f),
        };

        return x >= origin.X && x <= origin.X + 130f && y >= origin.Y && y <= origin.Y + 22f;
    }

    private static nint OnWindowMessage(nint hWnd, uint msg, nuint wParam, nint lParam)
    {
        switch (msg)
        {
            case NativeMethods.WM_NCHITTEST:
                return NativeMethods.HTCLIENT;

            case NativeMethods.WM_CLOSE:
                NativeMethods.ShowWindow(hWnd, NativeMethods.SW_HIDE);
                _current?.Closed?.Invoke();
                return nint.Zero;

            case NativeMethods.WM_LBUTTONDOWN:
                NativeMethods.SetCapture(hWnd);
                _current?.OnMouseDown(
                    (int)(short)(lParam & 0xFFFF),
                    (int)(short)((lParam >> 16) & 0xFFFF));
                return nint.Zero;

            case NativeMethods.WM_MOUSEMOVE:
                _current?.OnMouseMove((int)(short)(lParam & 0xFFFF));
                return nint.Zero;

            case NativeMethods.WM_LBUTTONUP:
                NativeMethods.ReleaseCapture();
                _current?.OnMouseUp();
                return nint.Zero;

            case NativeMethods.WM_KEYDOWN:
                if (wParam == 0x1B)
                {
                    NativeMethods.ShowWindow(hWnd, NativeMethods.SW_HIDE);
                    _current?.Closed?.Invoke();
                }

                return nint.Zero;

            case NativeMethods.WM_RENDER_FRAME:
                _current?.Render();
                return nint.Zero;

            case NativeMethods.WM_PAINT:
                // Окно рисуется через DirectComposition, поэтому системная
                // отрисовка не нужна: достаточно подтвердить регион, иначе
                // Windows будет бесконечно переотправлять WM_PAINT.
                NativeMethods.ValidateRect(hWnd, nint.Zero);
                return nint.Zero;

            default:
                break;
        }

        return NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        _titleFormat?.Dispose();
        _sectionFormat?.Dispose();
        _bodyFormat?.Dispose();
        _valueFormat?.Dispose();

        _backgroundBrush?.Dispose();
        _textBrush?.Dispose();
        _accentBrush?.Dispose();
        _trackBrush?.Dispose();

        _surface.Dispose();
        NativeMethods.DestroyWindow(Handle);
    }
}

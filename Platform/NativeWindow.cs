using System.Runtime.InteropServices;

namespace DesktopSnowOverlay.Platform;

/// <summary>
/// Полноэкранное окно-оверлей поверх рабочего стола.
/// Окно полностью click-through, не активируется и не влияет на ввод.
/// </summary>
internal sealed class NativeWindow : IDisposable
{
    private const string ClassName = "DesktopSnowOverlayWindow";

    /// <summary>
    /// Вариант расширенных стилей окна оверлея. Выбирается переменной
    /// окружения DSNOW_OVERLAY_VARIANT (A, B или C) — нужно для сравнительного
    /// теста click-through и прозрачности.
    /// </summary>
    internal enum OverlayStyleVariant
    {
        /// <summary>Вариант A: WS_EX_LAYERED | WS_EX_TRANSPARENT | TOOLWINDOW | NOACTIVATE.</summary>
        A,

        /// <summary>Вариант B: A + WS_EX_NOREDIRECTIONBITMAP.</summary>
        B,

        /// <summary>Вариант C: текущий стиль без WS_EX_LAYERED.</summary>
        C,
    }

    private static readonly WindowProc WindowProcedure = OnWindowMessage;

    // Оверлей создаётся в единственном экземпляре, поэтому ссылка на него
    // хранится статически: оконная процедура должна быть статической.
    private static NativeWindow? _current;

    private readonly nint _instance;
    private bool _disposed;

    public NativeWindow()
    {
        _instance = NativeMethods.GetModuleHandle(null!);
        _current = this;

        var windowClass = new WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(WindowProcedure),
            hInstance = _instance,
            lpszClassName = Marshal.StringToHGlobalUni(ClassName),
            // Фон не рисуется системой: окно выводится через DirectComposition,
            // иначе появляется чёрный прямоугольник.
            hbrBackground = IntPtr.Zero,
        };

        if (NativeMethods.RegisterClassEx(ref windowClass) == 0)
        {
            throw new InvalidOperationException("Не удалось зарегистрировать класс окна оверлея.");
        }

        int x = NativeMethods.GetSystemMetrics(NativeMethods.SM_XVIRTUALSCREEN);
        int y = NativeMethods.GetSystemMetrics(NativeMethods.SM_YVIRTUALSCREEN);
        int width = NativeMethods.GetSystemMetrics(NativeMethods.SM_CXVIRTUALSCREEN);
        int height = NativeMethods.GetSystemMetrics(NativeMethods.SM_CYVIRTUALSCREEN);

        OverlayStyleVariant variant = ResolveVariant();
        int exStyle = BuildExStyle(variant);

        Handle = NativeMethods.CreateWindowEx(
            exStyle,
            ClassName,
            "DesktopSnowOverlay",
            unchecked((int)NativeMethods.WS_POPUP),
            x,
            y,
            width,
            height,
            nint.Zero,
            nint.Zero,
            _instance,
            nint.Zero);

        if (Handle == nint.Zero)
        {
            throw new InvalidOperationException("Не удалось создать окно оверлея.");
        }

        ApplyLayeredAttributes(variant);
        Variant = variant;

        // Свойство NonRudeHWND должно быть установлено до первого ShowWindow:
        // оболочка (Shell) проверяет его у окна, перекрывающего рабочий стол,
        // и при его наличии не считает такое окно «наглым» (rude), поэтому
        // автоскрываемая панель задач продолжает появляться при наведении.
        ApplyNonRudeProperty();

        NativeMethods.WTSRegisterSessionNotification(Handle, NativeMethods.NOTIFY_FOR_THIS_SESSION);
    }

    /// <summary>Вариант стилей оверлея, применённый при создании окна.</summary>
    public OverlayStyleVariant Variant { get; private set; }

    /// <summary>Читает вариант из переменной окружения DSNOW_OVERLAY_VARIANT.</summary>
    private static OverlayStyleVariant ResolveVariant()
    {
        string? raw = Environment.GetEnvironmentVariable("DSNOW_OVERLAY_VARIANT");

        return raw?.Trim().ToUpperInvariant() switch
        {
            "B" => OverlayStyleVariant.B,
            "C" => OverlayStyleVariant.C,
            _ => OverlayStyleVariant.A,
        };
    }

    /// <summary>Собирает расширенные стили окна для выбранного варианта.</summary>
    private static int BuildExStyle(OverlayStyleVariant variant)
    {
        return variant switch
        {
            OverlayStyleVariant.A =>
                NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE,
            OverlayStyleVariant.B =>
                NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_NOREDIRECTIONBITMAP | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE,
            _ =>
                NativeMethods.WS_EX_NOREDIRECTIONBITMAP | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE,
        };
    }

    /// <summary>
    /// Для вариантов с WS_EX_LAYERED выставляет прозрачность через
    /// SetLayeredWindowAttributes с LWA_ALPHA (без LWA_COLORKEY) и пишет
    /// результат вызова и GetLastError в диагностику.
    /// </summary>
    private void ApplyLayeredAttributes(OverlayStyleVariant variant)
    {
        int actualExStyle = (int)NativeMethods.GetWindowLongPtr(Handle, NativeMethods.GWL_EXSTYLE);
        Diagnostics.Log($"overlay variant={variant} exStyle=0x{actualExStyle:X8}");

        if (variant == OverlayStyleVariant.C)
        {
            return;
        }

        bool ok = NativeMethods.SetLayeredWindowAttributes(Handle, 0, 255, (uint)NativeMethods.LWA_ALPHA);
        uint error = (uint)Marshal.GetLastWin32Error();

        Diagnostics.Log(
            $"SetLayeredWindowAttributes(hwnd=0x{Handle:X}, key=0, alpha=255, LWA_ALPHA) -> {ok}, GetLastError={error}");
    }

    /// <summary>
    /// Имя свойства, которое оболочка Windows (Shell) использует как признак
    /// «ненаглого» окна, перекрывающего рабочий стол. Благодаря ему
    /// автоскрываемая панель задач продолжает появляться при наведении на край.
    /// </summary>
    private const string NonRudePropertyName = "NonRudeHWND";

    /// <summary>
    /// Устанавливает свойство NonRudeHWND на главное окно оверлея.
    /// Вызывается сразу после CreateWindowEx и до первого ShowWindow.
    /// Ошибка не приводит к падению: результат пишется в диагностику.
    /// </summary>
    private void ApplyNonRudeProperty()
    {
        bool ok = NativeMethods.SetProp(Handle, NonRudePropertyName, (nint)1);
        uint error = (uint)Marshal.GetLastWin32Error();

        if (ok)
        {
            Diagnostics.Log($"SetPropW(hwnd=0x{Handle:X}, '{NonRudePropertyName}', TRUE) -> True, GetLastError={error}");
        }
        else
        {
            Diagnostics.Log(
                $"ВНИМАНИЕ: SetPropW(hwnd=0x{Handle:X}, '{NonRudePropertyName}', TRUE) -> False, GetLastError={error}. " +
                "Автоскрываемая панель задач может не появляться.");
        }
    }

    /// <summary>
    /// Снимает свойство NonRudeHWND при уничтожении окна.
    /// Вызывается из WM_NCDESTROY: снятие свойства в HideOverlay()
    /// или при временной паузе не выполняется намеренно.
    /// </summary>
    private static void RemoveNonRudeProperty(nint hwnd)
    {
        bool ok = NativeMethods.RemoveProp(hwnd, NonRudePropertyName);
        uint error = (uint)Marshal.GetLastWin32Error();

        if (ok)
        {
            Diagnostics.Log($"RemovePropW(hwnd=0x{hwnd:X}, '{NonRudePropertyName}') -> True, GetLastError={error}");
        }
        else
        {
            Diagnostics.Log(
                $"ВНИМАНИЕ: RemovePropW(hwnd=0x{hwnd:X}, '{NonRudePropertyName}') -> False, GetLastError={error}");
        }
    }

    /// <summary>Дескриптор окна.</summary>
    public nint Handle { get; }

    /// <summary>Событие изменения геометрии экрана (дисплей, DPI).</summary>
    public Action? DisplayChanged;

    /// <summary>Событие блокировки/разблокировки сессии.</summary>
    public Action<bool>? SessionStateChanged;

    /// <summary>Событие suspend/resume системы.</summary>
    public Action<bool>? SystemSuspendChanged;

    /// <summary>Показывает окно без активации.</summary>
    public void ShowOverlay()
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
    }

    /// <summary>Скрывает окно.</summary>
    public void HideOverlay()
    {
        NativeMethods.ShowWindow(Handle, NativeMethods.SW_HIDE);
    }

    /// <summary>Возвращает текущую геометрию виртуального экрана.</summary>
    public (int X, int Y, int Width, int Height) GetVirtualScreenRect()
    {
        return (
            NativeMethods.GetSystemMetrics(NativeMethods.SM_XVIRTUALSCREEN),
            NativeMethods.GetSystemMetrics(NativeMethods.SM_YVIRTUALSCREEN),
            NativeMethods.GetSystemMetrics(NativeMethods.SM_CXVIRTUALSCREEN),
            NativeMethods.GetSystemMetrics(NativeMethods.SM_CYVIRTUALSCREEN));
    }

    private static nint OnWindowMessage(nint hWnd, uint msg, nuint wParam, nint lParam)
    {
        switch (msg)
        {
            case NativeMethods.WM_MOUSEACTIVATE:
                return NativeMethods.MA_NOACTIVATE;

            case NativeMethods.WM_NCHITTEST:
                return NativeMethods.HTTRANSPARENT;

            case NativeMethods.WM_DISPLAYCHANGE:
                _current?.DisplayChanged?.Invoke();
                break;

            case NativeMethods.WM_ERASEBKGND:
                // Фон не заливается: система не должна стирать кадр DirectComposition.
                return 1;

            case NativeMethods.WM_PAINT:
                // Окно выводится через DirectComposition, системная отрисовка
                // не нужна: подтверждаем регион, иначе Windows бесконечно
                // переотправляет WM_PAINT.
                NativeMethods.ValidateRect(hWnd, nint.Zero);
                break;

            case NativeMethods.WM_DPICHANGED:
                _current?.DisplayChanged?.Invoke();
                break;

            case NativeMethods.WM_WTSSESSION_CHANGE:
                if (wParam == NativeMethods.WTS_SESSION_LOCK)
                {
                    _current?.SessionStateChanged?.Invoke(true);
                }
                else if (wParam == NativeMethods.WTS_SESSION_UNLOCK)
                {
                    _current?.SessionStateChanged?.Invoke(false);
                }

                break;

            case NativeMethods.WM_POWERBROADCAST:
                if (wParam == NativeMethods.PBT_APMSUSPEND)
                {
                    _current?.SystemSuspendChanged?.Invoke(true);
                }
                else if (wParam == NativeMethods.PBT_APMRESUMEAUTOMATIC)
                {
                    _current?.SystemSuspendChanged?.Invoke(false);
                }

                break;

            case NativeMethods.WM_NCDESTROY:
                // Свойство NonRudeHWND снимается только при уничтожении главного
                // окна оверлея: HideOverlay() и временная пауза его не трогают.
                if (_current is not null && hWnd == _current.Handle)
                {
                    RemoveNonRudeProperty(hWnd);
                }

                break;

            case NativeMethods.WM_DESTROY:
                NativeMethods.PostQuitMessage(0);
                break;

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

        NativeMethods.WTSUnRegisterSessionNotification(Handle);
        NativeMethods.DestroyWindow(Handle);
    }
}

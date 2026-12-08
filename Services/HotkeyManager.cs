using System.Globalization;
using System.Text;
using DesktopSnowOverlay.Platform;

namespace DesktopSnowOverlay.Services;

/// <summary>
/// Регистрация глобальных горячих клавиш через Win32 RegisterHotKey.
/// Комбинации описываются строкой вида "Ctrl+Alt+Shift+S".
/// </summary>
internal sealed class HotkeyManager : IDisposable
{
    private readonly nint _windowHandle;
    private readonly Dictionary<string, int> _actionIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, string> _idActions = new();
    private bool _disposed;

    public HotkeyManager(nint windowHandle)
    {
        _windowHandle = windowHandle;
    }

    /// <summary>Обработчик нажатия горячей клавиши (идентификатор действия).</summary>
    public Action<int>? HotkeyPressed;

    /// <summary>Действия, на которые назначаются горячие клавиши.</summary>
    private static readonly (string Action, int Id)[] KnownActions =
    {
        ("ToggleSnow", NativeMethods.HOTKEY_ID_TOGGLE_SNOW),
        ("ToggleSettings", NativeMethods.HOTKEY_ID_TOGGLE_SETTINGS),
        ("IncreaseDensity", NativeMethods.HOTKEY_ID_INCREASE_DENSITY),
        ("DecreaseDensity", NativeMethods.HOTKEY_ID_DECREASE_DENSITY),
        ("IncreaseSpeed", NativeMethods.HOTKEY_ID_INCREASE_SPEED),
        ("DecreaseSpeed", NativeMethods.HOTKEY_ID_DECREASE_SPEED),
        ("ToggleFps", NativeMethods.HOTKEY_ID_TOGGLE_FPS),
        ("ResetSnowParameters", NativeMethods.HOTKEY_ID_RESET_SNOW),
        ("ExitApp", NativeMethods.HOTKEY_ID_EXIT),
    };

    /// <summary>Регистрирует комбинации для указанных действий.</summary>
    public void Register(IDictionary<string, string> bindings)
    {
        UnregisterAll();

        foreach ((string action, int id) in KnownActions)
        {
            if (!bindings.TryGetValue(action, out string? binding))
            {
                continue;
            }

            if (!TryParse(binding, out uint modifiers, out uint virtualKey))
            {
                continue;
            }

            if (!NativeMethods.RegisterHotKey(_windowHandle, id, modifiers | NativeMethods.MOD_NOREPEAT, virtualKey))
            {
                continue;
            }

            _actionIds[action] = id;
            _idActions[id] = action;
        }
    }

    /// <summary>Снимает все регистрации.</summary>
    public void UnregisterAll()
    {
        foreach (int id in _idActions.Keys)
        {
            NativeMethods.UnregisterHotKey(_windowHandle, id);
        }

        _idActions.Clear();
        _actionIds.Clear();
    }

    /// <summary>Обрабатывает WM_HOTKEY.</summary>
    public void HandleHotKey(int id)
    {
        if (_idActions.TryGetValue(id, out string? action))
        {
            HotkeyPressed?.Invoke(id);
        }
    }

    /// <summary>Разбирает строку комбинации в модификаторы и виртуальную клавишу.</summary>
    public static bool TryParse(string? binding, out uint modifiers, out uint virtualKey)
    {
        modifiers = 0;
        virtualKey = 0;

        if (string.IsNullOrWhiteSpace(binding))
        {
            return false;
        }

        foreach (string part in binding.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl" or "control":
                    modifiers |= NativeMethods.MOD_CONTROL;
                    break;
                case "alt":
                    modifiers |= NativeMethods.MOD_ALT;
                    break;
                case "shift":
                    modifiers |= NativeMethods.MOD_SHIFT;
                    break;
                case "win":
                    modifiers |= NativeMethods.MOD_WIN;
                    break;
                default:
                    virtualKey = ParseKey(part);
                    if (virtualKey == 0)
                    {
                        return false;
                    }

                    break;
            }
        }

        return virtualKey != 0;
    }

    /// <summary>Преобразует имя клавиши в виртуальный код.</summary>
    private static uint ParseKey(string key)
    {
        switch (key.ToLowerInvariant())
        {
            case "up":
            case "uparrow":
                return 0x26;
            case "down":
            case "downarrow":
                return 0x28;
            case "left":
            case "leftarrow":
                return 0x25;
            case "right":
            case "rightarrow":
                return 0x27;
            case "space":
                return 0x20;
            case "tab":
                return 0x09;
            case "enter":
            case "return":
                return 0x0D;
            default:
                break;
        }

        if (key.Length == 1)
        {
            char c = char.ToUpperInvariant(key[0]);
            if (c is >= 'A' and <= 'Z')
            {
                return c;
            }

            if (c is >= '0' and <= '9')
            {
                return c;
            }

            return 0;
        }

        if (key.StartsWith("F", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(key[1..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int functionKey)
            && functionKey is >= 1 and <= 24)
        {
            return (uint)(0x70 + functionKey - 1);
        }

        return 0;
    }

    /// <summary>Преобразует комбинацию в читаемый вид.</summary>
    public static string Describe(string? binding)
    {
        if (string.IsNullOrWhiteSpace(binding))
        {
            return string.Empty;
        }

        var builder = new StringBuilder();

        foreach (string part in binding.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (builder.Length > 0)
            {
                builder.Append(" + ");
            }

            builder.Append(part);
        }

        return builder.ToString();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        UnregisterAll();
    }
}

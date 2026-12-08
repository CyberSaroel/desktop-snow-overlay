using DesktopSnowOverlay.Services;

namespace DesktopSnowOverlay.Platform;

/// <summary>
/// Управление значком в трее: показ/скрытие, контекстное меню и обработка
/// кликов по значку.
/// </summary>
internal sealed class TrayManager : IDisposable
{
    private const int TrayIconId = 1;

    private const uint CommandToggleSnow = 1001;
    private const uint CommandOpenSettings = 1002;
    private const uint CommandPauseOnLock = 1003;
    private const uint CommandReset = 1004;
    private const uint CommandExit = 1005;

    private readonly nint _windowHandle;
    private readonly TrayIcon _icon;
    private bool _disposed;

    public TrayManager(nint windowHandle)
    {
        _windowHandle = windowHandle;
        _icon = new TrayIcon(windowHandle, TrayIconId);
        _icon.Show("DesktopSnowOverlay");
    }

    /// <summary>Вкл/выкл снег.</summary>
    public Action? ToggleSnowRequested;

    /// <summary>Открыть окно настроек.</summary>
    public Action? OpenSettingsRequested;

    /// <summary>Изменить режим паузы при блокировке.</summary>
    public Action? TogglePauseOnLockRequested;

    /// <summary>Сбросить параметры снега.</summary>
    public Action? ResetRequested;

    /// <summary>Завершение приложения.</summary>
    public Action? ExitRequested;

    /// <summary>Обрабатывает сообщения трея.</summary>
    public void HandleTrayMessage(nint lParam)
    {
        int message = (int)(lParam & 0xFFFF);

        if (message == NativeMethods.WM_LBUTTONDBLCLK)
        {
            ToggleSnowRequested?.Invoke();
            return;
        }

        if (message == NativeMethods.WM_RBUTTONUP || message == NativeMethods.WM_CONTEXTMENU)
        {
            ShowContextMenu();
        }
    }

    /// <summary>Строит и показывает контекстное меню трея.</summary>
    private void ShowContextMenu()
    {
        nint menu = NativeMethods.CreatePopupMenu();

        try
        {
            NativeMethods.AppendMenu(menu, NativeMethods.MF_STRING, CommandToggleSnow, "Снег: Вкл");
            NativeMethods.AppendMenu(menu, NativeMethods.MF_STRING, CommandOpenSettings, "Настройки...");
            NativeMethods.AppendMenu(menu, NativeMethods.MF_STRING, CommandPauseOnLock, "Пауза при блокировке");
            NativeMethods.AppendMenu(menu, NativeMethods.MF_STRING, CommandReset, "Сбросить параметры снега");
            NativeMethods.AppendMenu(menu, NativeMethods.MF_SEPARATOR, 0, string.Empty);
            NativeMethods.AppendMenu(menu, NativeMethods.MF_STRING, CommandExit, "Выход");

            NativeMethods.GetCursorPos(out POINT cursor);
            NativeMethods.SetForegroundWindow(_windowHandle);

            uint command = NativeMethods.TrackPopupMenu(
                menu,
                NativeMethods.TPM_RIGHTBUTTON | NativeMethods.TPM_RETURNCMD | NativeMethods.TPM_NONOTIFY,
                cursor.X,
                cursor.Y,
                0,
                0,
                _windowHandle,
                nint.Zero);

            NativeMethods.PostMessage(_windowHandle, 0, 0, 0);

            switch (command)
            {
                case CommandToggleSnow:
                    ToggleSnowRequested?.Invoke();
                    break;
                case CommandOpenSettings:
                    OpenSettingsRequested?.Invoke();
                    break;
                case CommandPauseOnLock:
                    TogglePauseOnLockRequested?.Invoke();
                    break;
                case CommandReset:
                    ResetRequested?.Invoke();
                    break;
                case CommandExit:
                    ExitRequested?.Invoke();
                    break;
                default:
                    break;
            }
        }
        finally
        {
            NativeMethods.DestroyMenu(menu);
        }
    }

    /// <summary>Обновляет подсказку значка.</summary>
    public void UpdateTooltip(string tip)
    {
        _icon.Show(tip);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _icon.Dispose();
    }
}


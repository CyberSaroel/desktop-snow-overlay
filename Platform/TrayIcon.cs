using System.Runtime.InteropServices;

namespace DesktopSnowOverlay.Platform;

/// <summary>
/// Значок в системном трее: создаётся программно (DIB + CreateIconIndirect),
/// без внешних .ico-файлов.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private const int IconSize = 32;

    private readonly nint _windowHandle;
    private readonly int _iconId;
    private nint _iconHandle;
    private nint _bitmapColor;
    private bool _disposed;

    public TrayIcon(nint windowHandle, int iconId)
    {
        _windowHandle = windowHandle;
        _iconId = iconId;

        CreateIcon();
    }

    /// <summary>Дескриптор созданной иконки (для передачи в NOTIFYICONDATA).</summary>
    public nint IconHandle => _iconHandle;

    /// <summary>Добавляет или обновляет значок в трее.</summary>
    public void Show(string tip)
    {
        var data = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _windowHandle,
            uID = _iconId,
            uFlags = NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP,
            uCallbackMessage = NativeMethods.WM_TRAYICON,
            hIcon = _iconHandle,
        };

        data.SetTip(tip);

        if (!NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_ADD, ref data))
        {
            LogFailure();
        }
    }

    /// <summary>Удаляет значок из трея.</summary>
    public void Hide()
    {
        var data = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _windowHandle,
            uID = _iconId,
        };

        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_DELETE, ref data);
    }

    private void CreateIcon()
    {
        var bitmapInfo = new BITMAPINFO();
        bitmapInfo.bmiHeader.biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>();
        bitmapInfo.bmiHeader.biWidth = IconSize;
        bitmapInfo.bmiHeader.biHeight = IconSize * 2;
        bitmapInfo.bmiHeader.biPlanes = 1;
        bitmapInfo.bmiHeader.biBitCount = 32;
        bitmapInfo.bmiHeader.biCompression = NativeMethods.BI_RGB;

        nint screenDc = NativeMethods.GetDC(nint.Zero);
        nint memoryDc = NativeMethods.CreateCompatibleDC(screenDc);

        _bitmapColor = NativeMethods.CreateDIBSection(screenDc, ref bitmapInfo, 0, out nint bits, nint.Zero, 0);
        nint previous = NativeMethods.SelectObject(memoryDc, _bitmapColor);

        // Рисуем простую снежинку: белый круг с прозрачным фоном.
        unsafe
        {
            uint* pixels = (uint*)bits;

            for (int y = 0; y < IconSize; y++)
            {
                for (int x = 0; x < IconSize; x++)
                {
                    float dx = x - (IconSize / 2f);
                    float dy = y - (IconSize / 2f);
                    float distance = MathF.Sqrt((dx * dx) + (dy * dy));

                    byte alpha = distance <= (IconSize / 2f) - 1f ? (byte)255 : (byte)0;
                    pixels[(y * IconSize) + x] = alpha | (0xFFu << 8) | (0xFFu << 16) | (0xFFu << 24);
                }
            }
        }

        var iconInfo = new ICONINFO
        {
            fIcon = 1,
            hbmColor = _bitmapColor,
            hbmMask = nint.Zero,
        };

        _iconHandle = NativeMethods.CreateIconIndirect(ref iconInfo);

        NativeMethods.SelectObject(memoryDc, previous);
        NativeMethods.ReleaseDC(nint.Zero, screenDc);
    }

    /// <summary>Записывает в лог ошибку добавления значка в трей.</summary>
    private static void LogFailure()
    {
        try
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string directory = Path.Combine(appData, "DesktopSnowOverlay");
            Directory.CreateDirectory(directory);
            File.AppendAllText(
                Path.Combine(directory, "error.log"),
                $"Shell_NotifyIcon(NIM_ADD) failed, error={NativeMethods.GetLastError()}{Environment.NewLine}");
        }
        catch
        {
            // Диагностика не должна превращать ошибку в новую ошибку.
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        Hide();

        if (_iconHandle != nint.Zero)
        {
            NativeMethods.DestroyIcon(_iconHandle);
            _iconHandle = nint.Zero;
        }

        if (_bitmapColor != nint.Zero)
        {
            NativeMethods.DeleteObject(_bitmapColor);
            _bitmapColor = nint.Zero;
        }
    }
}

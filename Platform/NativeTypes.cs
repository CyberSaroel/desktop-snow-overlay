using System.Runtime.InteropServices;

namespace DesktopSnowOverlay.Platform;

/// <summary>Структура POINT (Win32).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct POINT
{
    public int X;
    public int Y;
}

/// <summary>Структура MSG (Win32).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct MSG
{
    public nint hwnd;
    public uint message;
    public nuint wParam;
    public nint lParam;
    public uint time;
    public POINT pt;
}

/// <summary>Структура WNDCLASSEX (Win32).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct WNDCLASSEX
{
    public uint cbSize;
    public uint style;
    public nint lpfnWndProc;
    public int cbClsExtra;
    public int cbWndExtra;
    public nint hInstance;
    public nint hIcon;
    public nint hCursor;
    public nint hbrBackground;
    public nint lpszMenuName;
    public nint lpszClassName;
    public nint hIconSm;
}

/// <summary>Структура NOTIFYICONDATA (Win32, Unicode).</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct NOTIFYICONDATA
{
    public int cbSize;
    public nint hWnd;
    public int uID;
    public int uFlags;
    public int uCallbackMessage;
    public nint hIcon;
    public fixed byte szTip[128];
    public int dwState;
    public int dwStateMask;
    public fixed byte szInfo[256];
    public uint uTimeoutOrVersion;
    public fixed byte szInfoTitle[128];
    public int dwInfoFlags;
    public Guid guidItem;
    public nint hBalloonIcon;

    /// <summary>Копирует UTF-16 строку в буфер подсказки трея.</summary>
    public void SetTip(string? value)
    {
        fixed (byte* buffer = szTip)
        {
            WriteUtf16(buffer, 128, value);
        }
    }

    /// <summary>Копирует UTF-16 строку в буфер текста balloon-сообщения.</summary>
    public void SetInfo(string? value)
    {
        fixed (byte* buffer = szInfo)
        {
            WriteUtf16(buffer, 256, value);
        }
    }

    /// <summary>Копирует UTF-16 строку в буфер заголовка balloon-сообщения.</summary>
    public void SetInfoTitle(string? value)
    {
        fixed (byte* buffer = szInfoTitle)
        {
            WriteUtf16(buffer, 128, value);
        }
    }

    private static unsafe void WriteUtf16(byte* buffer, int capacity, string? value)
    {
        if (value is null)
        {
            buffer[0] = 0;
            buffer[1] = 0;
            return;
        }

        int count = Math.Min(value.Length, capacity - 1);
        for (int i = 0; i < count; i++)
        {
            char c = value[i];
            buffer[i * 2] = (byte)(c & 0xFF);
            buffer[(i * 2) + 1] = (byte)((c >> 8) & 0xFF);
        }

        buffer[count * 2] = 0;
        buffer[(count * 2) + 1] = 0;
    }
}

/// <summary>Структура BITMAPINFOHEADER (Win32 GDI).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct BITMAPINFOHEADER
{
    public uint biSize;
    public int biWidth;
    public int biHeight;
    public ushort biPlanes;
    public ushort biBitCount;
    public uint biCompression;
    public uint biSizeImage;
    public int biXPelsPerMeter;
    public int biYPelsPerMeter;
    public uint biClrUsed;
    public uint biClrImportant;
}

/// <summary>Структура BITMAPINFO (Win32 GDI).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct BITMAPINFO
{
    public BITMAPINFOHEADER bmiHeader;
    public uint bmiColors0;
    public uint bmiColors1;
    public uint bmiColors2;
}

/// <summary>Структура ICONINFO (Win32, без булевых полей — для blittable-маршалинга).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ICONINFO
{
    public int fIcon;
    public uint xHotspot;
    public uint yHotspot;
    public nint hbmMask;
    public nint hbmColor;
}

using System.Runtime.InteropServices;

namespace DesktopSnowOverlay.Platform;

/// <summary>
/// Win32 API и константы, используемые приложением. Все вызовы объявлены
/// через AOT-совместимый <see cref="LibraryImportAttribute"/>.
/// </summary>
internal static partial class NativeMethods
{
    internal const int WS_POPUP = unchecked((int)0x80000000);
    internal const int WS_VISIBLE = 0x10000000;
    internal const int WS_CAPTION = 0x00C00000;
    internal const int WS_SYSMENU = 0x00080000;
    internal const int WS_THICKFRAME = 0x00040000;
    internal const int WS_MINIMIZEBOX = 0x00020000;
    internal const int WS_MAXIMIZEBOX = 0x00010000;
    internal const int WS_CLIPCHILDREN = 0x02000000;
    internal const int WS_CLIPSIBLINGS = 0x04000000;

    internal const int WS_EX_LAYERED = 0x00080000;
    internal const int WS_EX_TRANSPARENT = 0x00000020;
    internal const int WS_EX_TOOLWINDOW = 0x00000080;
    internal const int WS_EX_NOACTIVATE = 0x08000000;
    internal const int WS_EX_APPWINDOW = 0x00040000;
    internal const int WS_EX_TOPMOST = 0x00000008;
    internal const int WS_EX_NOREDIRECTIONBITMAP = 0x00200000;

    internal const int SW_HIDE = 0;
    internal const int SW_SHOWNORMAL = 1;
    internal const int SW_SHOWNOACTIVATE = 4;
    internal const int SW_SHOW = 5;

    internal const int SWP_NOSIZE = 0x0001;
    internal const int SWP_NOMOVE = 0x0002;
    internal const int SWP_NOACTIVATE = 0x0010;
    internal const int SWP_SHOWWINDOW = 0x0040;
    internal const int SWP_NOZORDER = 0x0004;

    internal const int LWA_ALPHA = 0x00000002;

    internal const int GWL_EXSTYLE = -20;

    internal const int SM_XVIRTUALSCREEN = 76;
    internal const int SM_YVIRTUALSCREEN = 77;
    internal const int SM_CXVIRTUALSCREEN = 78;
    internal const int SM_CYVIRTUALSCREEN = 79;

    internal const int WM_ERASEBKGND = 0x0014;
    internal const int WM_DESTROY = 0x0002;
    internal const int WM_PAINT = 0x000F;
    internal const int WM_SIZE = 0x0005;
    internal const int WM_CLOSE = 0x0010;
    internal const int WM_QUIT = 0x0012;
    internal const int WM_SETFOCUS = 0x0007;
    internal const int WM_KILLFOCUS = 0x0008;
    internal const int WM_ACTIVATE = 0x0006;
    internal const int WM_NCHITTEST = 0x0084;
    internal const int WM_NCDESTROY = 0x0082;
    internal const int WM_MOUSEACTIVATE = 0x0021;
    internal const int WM_LBUTTONDOWN = 0x0201;
    internal const int WM_LBUTTONUP = 0x0202;
    internal const int WM_MOUSEMOVE = 0x0200;
    internal const int WM_MOUSEWHEEL = 0x020A;
    internal const int WM_KEYDOWN = 0x0100;
    internal const int WM_KEYUP = 0x0101;
    internal const int WM_SYSKEYDOWN = 0x0104;
    internal const int WM_CHAR = 0x0102;
    internal const int WM_DISPLAYCHANGE = 0x007E;
    internal const int WM_DPICHANGED = 0x02E0;
    internal const int WM_POWERBROADCAST = 0x0218;
    internal const int WM_HOTKEY = 0x0312;
    internal const int WM_WTSSESSION_CHANGE = 0x02B1;
    internal const int WM_CAPTURECHANGED = 0x0215;
    internal const int WM_APP = 0x8000;

    internal const int WM_TRAYICON = WM_APP + 1;
    internal const int WM_SETTINGS_DIRTY = WM_APP + 2;
    internal const int WM_RENDER_FRAME = WM_APP + 3;

    internal const int MA_NOACTIVATE = 3;
    internal const int HTTRANSPARENT = -1;
    internal const int HTCLIENT = 1;
    internal const int HTCAPTION = 2;

    internal const int PBT_APMSUSPEND = 0x0004;
    internal const int PBT_APMRESUMEAUTOMATIC = 0x0012;

    internal const int WTS_SESSION_LOCK = 0x0007;
    internal const int WTS_SESSION_UNLOCK = 0x0008;
    internal const int NOTIFY_FOR_THIS_SESSION = 0;

    internal const uint MOD_ALT = 0x0001;
    internal const uint MOD_CONTROL = 0x0002;
    internal const uint MOD_SHIFT = 0x0004;
    internal const uint MOD_WIN = 0x0008;
    internal const uint MOD_NOREPEAT = 0x4000;

    internal const int HOTKEY_ID_TOGGLE_SNOW = 0x0001;
    internal const int HOTKEY_ID_TOGGLE_SETTINGS = 0x0002;
    internal const int HOTKEY_ID_INCREASE_DENSITY = 0x0003;
    internal const int HOTKEY_ID_DECREASE_DENSITY = 0x0004;
    internal const int HOTKEY_ID_INCREASE_SPEED = 0x0005;
    internal const int HOTKEY_ID_DECREASE_SPEED = 0x0006;
    internal const int HOTKEY_ID_TOGGLE_FPS = 0x0007;
    internal const int HOTKEY_ID_RESET_SNOW = 0x0008;
    internal const int HOTKEY_ID_EXIT = 0x0009;

    internal const int NIM_ADD = 0x00000000;
    internal const int NIM_MODIFY = 0x00000001;
    internal const int NIM_DELETE = 0x00000002;
    internal const int NIF_MESSAGE = 0x00000001;
    internal const int NIF_ICON = 0x00000002;
    internal const int NIF_TIP = 0x00000004;

    internal const int WM_LBUTTONDBLCLK = 0x0203;
    internal const int WM_RBUTTONUP = 0x0205;
    internal const int WM_CONTEXTMENU = 0x007B;

    internal const int MF_STRING = 0x00000000;
    internal const int MF_SEPARATOR = 0x00000800;
    internal const int MF_POPUP = 0x00000010;
    internal const int MF_CHECKED = 0x00000008;

    internal const int TPM_RIGHTBUTTON = 0x0002;
    internal const int TPM_RETURNCMD = 0x0100;
    internal const int TPM_NONOTIFY = 0x0080;

    internal const uint PM_REMOVE = 0x0001;

    internal const int BI_RGB = 0;

    internal static readonly nint HWND_TOPMOST = new nint(-1);
    internal static readonly nint HWND_NOTOPMOST = new nint(-2);
    internal static readonly nint HWND_TOP = new nint(0);


}

using System.Runtime.InteropServices;

namespace DesktopSnowOverlay.Platform;

/// <summary>Делегат обработчика оконных сообщений.</summary>
[UnmanagedFunctionPointer(CallingConvention.Winapi)]
internal delegate nint WindowProc(nint hWnd, uint msg, nuint wParam, nint lParam);

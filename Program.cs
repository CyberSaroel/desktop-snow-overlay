using DesktopSnowOverlay.Core;
using DesktopSnowOverlay.Effects.Snow;
using DesktopSnowOverlay.Graphics;
using DesktopSnowOverlay.Platform;
using DesktopSnowOverlay.Services;

namespace DesktopSnowOverlay;

/// <summary>
/// Точка входа: инициализация, главный цикл кадров и обработка горячих клавиш.
/// </summary>
internal static class Program
{
    private const string MutexName = "Global\\DesktopSnowOverlay.SingleInstance";

    [STAThread]
    private static int Main()
    {
        using Mutex mutex = new(initiallyOwned: true, MutexName, out bool createdNew);

        if (!createdNew)
        {
            return 0;
        }

        try
        {
            Run();
            return 0;
        }
        catch (Exception exception)
        {
            WriteErrorLog(exception);
            ShowError(exception.Message);
            return 1;
        }
    }

    /// <summary>Пишет стек исключения в файл рядом с настройками.</summary>
    private static void WriteErrorLog(Exception exception)
    {
        try
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string directory = Path.Combine(appData, "DesktopSnowOverlay");
            Directory.CreateDirectory(directory);
            File.WriteAllText(
                Path.Combine(directory, "error.log"),
                exception.ToString(),
                new System.Text.UTF8Encoding(false));
        }
        catch
        {
            // Логирование не должно превращать ошибку в новую ошибку.
        }
    }

    private static void Run()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string settingsPath = Path.Combine(appData, "DesktopSnowOverlay", "settings.ini");
        string assetsDirectory = Path.Combine(appData, "DesktopSnowOverlay", "Assets");

        var settings = new SettingsStore(settingsPath);

        // Дефолтные привязки горячих клавиш. Пользователь может переопределить
        // их в settings.ini; значения, отсутствующие в файле, берутся отсюда.
        settings.Hotkeys.TryAdd("ToggleSnow", "Ctrl+Alt+Shift+S");
        settings.Hotkeys.TryAdd("ToggleSettings", "Ctrl+Alt+Shift+O");
        settings.Hotkeys.TryAdd("IncreaseDensity", "Ctrl+Alt+Shift+Up");
        settings.Hotkeys.TryAdd("DecreaseDensity", "Ctrl+Alt+Shift+Down");
        settings.Hotkeys.TryAdd("IncreaseSpeed", "Ctrl+Alt+Shift+Right");
        settings.Hotkeys.TryAdd("DecreaseSpeed", "Ctrl+Alt+Shift+Left");
        settings.Hotkeys.TryAdd("ToggleFps", "Ctrl+Alt+Shift+F");
        settings.Hotkeys.TryAdd("ResetSnowParameters", "Ctrl+Alt+Shift+R");
        settings.Hotkeys.TryAdd("ExitApp", "Ctrl+Alt+Shift+Q");

        GraphicsDevice graphics = GraphicsDevice.Create();

        using var overlay = new NativeWindow();
        using var composition = new CompositionBackend(graphics);
        using var renderer = new Direct2DRenderer(graphics, composition);
        using var effectManager = new EffectManager();
        using var hotkeys = new HotkeyManager(overlay.Handle);
        using var tray = new TrayManager(overlay.Handle);
        using var settingsWindow = new SettingsWindow(graphics, settings);

        var snow = new SnowEffect
        {
            DensityPercent = settings.DensityPercent,
            SpeedPercent = settings.SpeedPercent,
        };

        var context = new EffectContext(graphics.D2DContext, assetsDirectory);
        effectManager.Register(snow, context);

        bool sessionLocked = false;
        bool systemSuspended = false;
        bool userEnabled = settings.Enabled;
        bool isFirstFrame = true;
        bool running = true;
        long frameCount = 0;
        long loopCount = 0;

        long previousTimestamp = 0;

        void ReconcileRunningState()
        {
            bool shouldRun = userEnabled && !systemSuspended && !(sessionLocked && settings.PauseOnLock);

            if (shouldRun)
            {
                overlay.ShowOverlay();

                // Оверлей и окно настроек оба topmost: после подъёма оверлея
                // окно настроек возвращается наверх, иначе снег рисуется поверх него.
                settingsWindow.RaiseAboveOverlay();

                effectManager.ResumeAll();
                isFirstFrame = true;
            }
            else
            {
                overlay.HideOverlay();
                effectManager.SuspendAll();
            }
        }

        void ApplySettings()
        {
            snow.DensityPercent = settings.DensityPercent;
            snow.SpeedPercent = settings.SpeedPercent;
            snow.IsEnabled = settings.Enabled;
            settings.Save();
            ReconcileRunningState();
        }

        void ResizeSwapChain()
        {
            (int x, int y, int width, int height) = overlay.GetVirtualScreenRect();

            int bufferWidth = width;
            int bufferHeight = height;

            if (settings.RenderResolution != "Auto" && settings.RenderResolution.Contains('x'))
            {
                string[] parts = settings.RenderResolution.Split('x');
                if (parts.Length == 2
                    && int.TryParse(parts[0], out int parsedWidth)
                    && int.TryParse(parts[1], out int parsedHeight))
                {
                    bufferWidth = parsedWidth;
                    bufferHeight = parsedHeight;
                }
            }

            composition.Resize(bufferWidth, bufferHeight);
            renderer.RecreateTarget();
            renderer.SetLogicalResolution(width, height);

            context.LogicalWidth = width;
            context.LogicalHeight = height;
            effectManager.Resize(context, width, height);

            settingsWindow.BaseCount = snow.BaseCount;
            settingsWindow.ActiveCount = snow.ActiveCount;
        }

        void RenderFrame()
        {
            NativeMethods.QueryPerformanceCounter(out long timestamp);

            double deltaMs = 16.67;

            if (!isFirstFrame && previousTimestamp != 0 && NativeMethods.QueryPerformanceFrequency(out long frequency))
            {
                deltaMs = (timestamp - previousTimestamp) * 1000.0 / frequency;
            }

            previousTimestamp = timestamp;

            var frameTime = new FrameTime(deltaMs, isFirstFrame);
            isFirstFrame = false;

            effectManager.Update(in frameTime, context);

            renderer.BeginFrame();
            effectManager.Render(graphics.D2DContext, context);
            renderer.EndFrame();

            frameCount++;
        }

        overlay.DisplayChanged = () => ResizeSwapChain();

        overlay.SessionStateChanged = locked =>
        {
            sessionLocked = locked;
            ReconcileRunningState();
        };

        overlay.SystemSuspendChanged = suspended =>
        {
            systemSuspended = suspended;
            ReconcileRunningState();
        };

        tray.ToggleSnowRequested = () =>
        {
            userEnabled = !userEnabled;
            settings.Enabled = userEnabled;
            ApplySettings();
        };

        tray.OpenSettingsRequested = () =>
        {
            settingsWindow.SetHotkeys(settings.Hotkeys);
            settingsWindow.Show();
        };

        tray.TogglePauseOnLockRequested = () =>
        {
            settings.PauseOnLock = !settings.PauseOnLock;
            ApplySettings();
        };

        tray.ResetRequested = () =>
        {
            settings.ResetSnowParameters();
            ApplySettings();
            settingsWindow.Render();
        };

        tray.ExitRequested = () => running = false;

        settingsWindow.SettingsChanged = () => ApplySettings();
        settingsWindow.Closed = () =>
        {
            // Окно скрывает себя само; дополнительных действий не требуется.
        };

        hotkeys.HotkeyPressed = id =>
        {
            switch (id)
            {
                case NativeMethods.HOTKEY_ID_TOGGLE_SNOW:
                    userEnabled = !userEnabled;
                    settings.Enabled = userEnabled;
                    ApplySettings();
                    break;
                case NativeMethods.HOTKEY_ID_TOGGLE_SETTINGS:
                    settingsWindow.SetHotkeys(settings.Hotkeys);
                    settingsWindow.Show();
                    break;
                case NativeMethods.HOTKEY_ID_INCREASE_DENSITY:
                    settings.DensityPercent = Math.Clamp(settings.DensityPercent + 25, 10, 500);
                    ApplySettings();
                    break;
                case NativeMethods.HOTKEY_ID_DECREASE_DENSITY:
                    settings.DensityPercent = Math.Clamp(settings.DensityPercent - 25, 10, 500);
                    ApplySettings();
                    break;
                case NativeMethods.HOTKEY_ID_INCREASE_SPEED:
                    settings.SpeedPercent = Math.Clamp(settings.SpeedPercent + 25, 10, 500);
                    ApplySettings();
                    break;
                case NativeMethods.HOTKEY_ID_DECREASE_SPEED:
                    settings.SpeedPercent = Math.Clamp(settings.SpeedPercent - 25, 10, 500);
                    ApplySettings();
                    break;
                case NativeMethods.HOTKEY_ID_TOGGLE_FPS:
                    settings.TargetFPS = settings.TargetFPS == 30 ? 60 : 30;
                    ApplySettings();
                    break;
                case NativeMethods.HOTKEY_ID_RESET_SNOW:
                    settings.ResetSnowParameters();
                    ApplySettings();
                    break;
                case NativeMethods.HOTKEY_ID_EXIT:
                    running = false;
                    break;
                default:
                    break;
            }
        };

        (int startX, int startY, int startWidth, int startHeight) = overlay.GetVirtualScreenRect();
        composition.CreateForWindow(overlay.Handle, startWidth, startHeight);
        renderer.RecreateTarget();
        ResizeSwapChain();

        hotkeys.Register(settings.Hotkeys);
        settingsWindow.SetHotkeys(settings.Hotkeys);
        settings.Save();
        ReconcileRunningState();

        // Кадры отрисовываются по времени, а не по системному таймеру:
        // цикл опрашивает очередь сообщений и рисует кадр, когда прошло
        // достаточно времени с предыдущего. Такой подход не зависит от
        // WM_TIMER и не тратит CPU, когда ввода нет.
        uint currentPeriod = 0;

        void ApplyTimerInterval()
        {
            uint period = (uint)Math.Clamp(1000 / Math.Clamp(settings.TargetFPS, 1, 240), 10, 1000);
            currentPeriod = period;
        }

        ApplyTimerInterval();

        // Повышенное разрешение таймера: без него Sleep округляется до 15 мс,
        // и частота кадров получается заметно ниже заданной.
        NativeMethods.TimeBeginPeriod(1);

        NativeMethods.QueryPerformanceFrequency(out long qpcFrequency);
        NativeMethods.QueryPerformanceCounter(out long lastFrameStamp);
        long lastDiagnosticStamp = lastFrameStamp;

        while (running)
        {
            loopCount++;

            // Обрабатываем все накопленные сообщения: иначе ввод
            // (горячие клавиши, трей) обрабатывался бы с задержкой.
            while (NativeMethods.PeekMessage(out MSG message, nint.Zero, 0, 0, NativeMethods.PM_REMOVE))
            {
                if (message.message == NativeMethods.WM_QUIT)
                {
                    running = false;
                    break;
                }

                NativeMethods.TranslateMessage(ref message);
                NativeMethods.DispatchMessage(ref message);

                if (message.message == NativeMethods.WM_TRAYICON)
                {
                    tray.HandleTrayMessage(message.lParam);
                }
                else if (message.message == NativeMethods.WM_HOTKEY)
                {
                    hotkeys.HandleHotKey((int)message.wParam);
                }
            }

            if (!running)
            {
                break;
            }

            // Рендер, если с прошлого кадра прошло достаточно времени.
            NativeMethods.QueryPerformanceCounter(out long now);
            double elapsedMs = (now - lastFrameStamp) * 1000.0 / qpcFrequency;

            if (elapsedMs >= currentPeriod)
            {
                lastFrameStamp = now;

                if (userEnabled && !systemSuspended && !(sessionLocked && settings.PauseOnLock))
                {
                    RenderFrame();
                }
            }
            else
            {
                // Нет кадра — коротко спим, чтобы не крутить цикл вхолостую.
                // Пауза намеренно небольшая: более длинный Sleep округляется
                // вверх и снижает фактическую частоту кадров.
                NativeMethods.Sleep(1);
            }

            ApplyTimerInterval();

            // Диагностика пишется редко, чтобы не создавать лишний I/O.
            NativeMethods.QueryPerformanceCounter(out long diagnosticStamp);

            if ((diagnosticStamp - lastDiagnosticStamp) * 1000.0 / qpcFrequency >= 5000)
            {
                lastDiagnosticStamp = diagnosticStamp;
                WriteDiagnostics($"frames={frameCount} loops={loopCount}");
            }
        }

        WriteDiagnostics(frameCount, loopCount);

        NativeMethods.TimeEndPeriod(1);
    }

    /// <summary>Пишет счётчики кадров и итераций в лог (диагностика производительности).</summary>
    private static void WriteDiagnostics(long frameCount, long loopCount)
    {
        WriteDiagnostics($"frames={frameCount} loops={loopCount}");
    }

    /// <summary>Пишет диагностическое сообщение в лог.</summary>
    private static void WriteDiagnostics(string message)
    {
        try
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string directory = Path.Combine(appData, "DesktopSnowOverlay");
            Directory.CreateDirectory(directory);
            File.WriteAllText(
                Path.Combine(directory, "perf.log"),
                message + Environment.NewLine,
                new System.Text.UTF8Encoding(false));
        }
        catch
        {
            // Диагностика не должна превращать ошибку в новую ошибку.
        }
    }

    private static void ShowError(string message)
    {
        NativeMethods.MessageBox(nint.Zero, message, "DesktopSnowOverlay", 0x10);
    }
}

# DesktopSnowOverlay

Лёгкий эффект падающего снега поверх рабочего стола Windows 10/11.
Реализация: **C# / .NET 10 (NativeAOT) + Win32 + Direct3D 11 + DXGI + Direct2D + DirectComposition**.

Эталонный JavaScript-источник (`sources/src/snow.js`) использован как поведенческая
спецификация снега: параметры снежинок, формулы движения и правила переспавна
перенесены один-в-один.

## Возможности

- Полностью **click-through** оверлей: клики и ввод проходят сквозь окно,
  фокус не перехватывается, окно не появляется в списке задач.
- **Прозрачность** через premultiplied alpha композиционного swap chain
  (DirectComposition), без `UpdateLayeredWindow`.
- **Низкая нагрузка**: 30 FPS по умолчанию (переключается на 60), фиксированный
  пул частиц без аллокаций в кадре. Главный цикл опрашивает очередь сообщений
  (`PeekMessage`) и рисует кадр по истечении заданного интервала, поэтому
  в простое процесс почти не нагружает CPU (≈5% при 30 FPS).
  Для точности паузы между кадрами вызывается `timeBeginPeriod(1)`: без него
  `Sleep` округляется до 15 мс и фактическая частота кадров падает примерно вдвое.
- **Per-Monitor DPI Awareness V2** — задаётся через `app.manifest`.
- **Значок в трее** с меню: вкл/выкл снега, настройки, пауза при блокировке,
  сброс параметров, выход.
- **Горячие клавиши** (9 действий), сохраняются в `settings.ini`.
- **Окно настроек** — нативное окно DirectComposition с интерфейсом на
  Direct2D/DirectWrite: ползунки плотности и скорости, переключатели FPS и
  разрешения рендера.
- Корректная реакция на **блокировку сессии** и **уход системы в сон**:
  эффект приостанавливается и не тратит ресурсы.

## Структура проекта

```
snow-fx/
├── sources/                       # эталонные исходники (не изменяются)
├── DesktopSnowOverlay.csproj
├── app.manifest                   # Per-Monitor DPI Awareness V2
├── Program.cs                     # точка входа, цикл кадров, связывание всего
├── Core/
│   ├── FrameTime.cs               # readonly struct: DeltaMs/DeltaSeconds/IsFirstFrame
│   ├── EffectContext.cs           # логические размеры, DPI, контекст D2D, ресурсы
│   ├── IVisualEffect.cs           # контракт эффекта
│   └── EffectManager.cs           # реестр эффектов, сортировка по ZOrder, циклы
├── Platform/
│   ├── NativeWindow.cs            # окно-оверлей (click-through, topmost)
│   ├── SettingsWindow.cs          # окно настроек (Direct2D/DirectWrite)
│   ├── TrayManager.cs             # значок в трее и контекстное меню
│   ├── TrayIcon.cs                # программная иконка (DIB + CreateIconIndirect)
│   ├── WindowProc.cs              # делегат оконной процедуры
│   ├── NativeMethods.Constants.cs # константы Win32
│   ├── NativeMethods.User32.cs    # P/Invoke: user32
│   ├── NativeMethods.Interop.cs   # P/Invoke: shell32/gdi32/kernel32/wtsapi32
│   └── NativeTypes.cs             # blittable-структуры Win32
├── Graphics/
│   ├── GraphicsDevice.cs          # D3D11 + DXGI + D2D + DirectComposition + DirectWrite
│   ├── CompositionBackend.cs      # композиционный swap chain и визуальное дерево
│   ├── Direct2DRenderer.cs        # очистка кадра, transform, EndDraw/Present
│   └── GlassWindowSurface.cs      # отдельная поверхность для окна настроек
├── Effects/
│   └── Snow/
│       └── SnowEffect.cs          # порт поведения sources/src/snow.js
└── Services/
    ├── SettingsStore.cs           # чтение/запись %AppData%\DesktopSnowOverlay\settings.ini
    └── HotkeyManager.cs           # регистрация горячих клавиш (MOD_NOREPEAT)
```

## Сборка

Требуется .NET 10 SDK. Для NativeAOT-публикации дополнительно нужен
MSVC (Visual Studio 2022 Build Tools, компонент «Desktop Development with C++»).

```powershell
# обычная сборка
dotnet build

# запуск
dotnet run

# публикация NativeAOT (Release, win-x64)
dotnet publish -c Release -r win-x64
```

Если MSVC не установлен, публикация AOT завершится ошибкой
`Platform linker not found` — это ограничение окружения, а не кода:
IL-компиляция (ILC) при этом проходит успешно.

## Настройки

Файл `%AppData%\DesktopSnowOverlay\settings.ini`:

```ini
[General]
Enabled=true
TargetFPS=30          ; 30 или 60
RenderResolution=Auto ; Auto или 1920x1080 / 1366x768
PauseOnLock=true

[Snow]
DensityPercent=100    ; 10..500
SpeedPercent=100      ; 10..500

[Hotkeys]
Count=2
Binding1Action=ToggleSnow
Binding1Binding=Ctrl+Alt+Shift+S
Binding2Action=ToggleSettings
Binding2Binding=Ctrl+Alt+Shift+O
```

### Диагностика

В `%AppData%\DesktopSnowOverlay\` дополнительно пишутся:

- `error.log` — стек последнего необработанного исключения (создаётся только при сбое).
- `perf.log` — счётчики кадров и итераций главного цикла (обновляются раз в 5 секунд,
  удобно для проверки фактической частоты кадров и нагрузки на CPU).

Действия горячих клавиш: `ToggleSnow`, `ToggleSettings`, `IncreaseDensity`,
`DecreaseDensity`, `IncreaseSpeed`, `DecreaseSpeed`, `ToggleFps`,
`ResetSnowParameters`, `ExitApp`.

## Как это работает

1. `Program` создаёт графический контекст (`GraphicsDevice`): D3D11 device
   только на аппаратном адаптере (`DriverType.Hardware`, `BgraSupport`),
   DXGI factory, Direct2D device/context, DirectComposition device, DirectWrite factory.
2. Создаётся окно-оверлей на весь виртуальный экран
   (`WS_POPUP` + `WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE`).
   `WS_EX_LAYERED` обязателен: только layered-окно получает «честную»
   прозрачность ввода между процессами — `WM_NCHITTEST → HTTRANSPARENT`
   работает лишь внутри одного UI-потока, а `WS_EX_TRANSPARENT` на layered-окне
   отдаёт мышь окнам других процессов (проверено: клик по чужому окну доходит).
   Прозрачность задаётся `SetLayeredWindowAttributes(hwnd, 0, 255, LWA_ALPHA)`
   (без `LWA_COLORKEY`), при этом содержимое по-прежнему выводится
   композиционным swap chain с premultiplied alpha.
   `WM_NCHITTEST` возвращает `HTTRANSPARENT`, `WM_MOUSEACTIVATE` — `MA_NOACTIVATE`.
   Для диагностики вариант стилей выбирается переменной окружения
   `DSNOW_OVERLAY_VARIANT` (`A` — по умолчанию, `B` — с `WS_EX_NOREDIRECTIONBITMAP`,
   `C` — без `WS_EX_LAYERED`, только для сравнения).
   Сразу после `CreateWindowEx` и до первого `ShowWindow` главному HWND оверлея
   выставляется свойство `NonRudeHWND` (`SetPropW`). Оболочка Windows (Shell)
   не считает такое окно «наглым» (rude), поэтому автоскрываемая панель задач
   продолжает появляться при наведении мыши на край экрана. Свойство снимается
   в `WM_NCDESTROY` (`RemovePropW`); `HideOverlay()` и временная пауза его не
   трогают. Свойство ставится только на главное окно оверлея, не на окно настроек.
3. `CompositionBackend` создаёт композиционный swap chain
   (`B8G8R8A8_UNorm`, `AlphaMode.Premultiplied`, `SwapEffect.FlipSequential`,
   `Scaling.Stretch`, 2 буфера) и привязывает его к визуальному дереву
   DirectComposition (`CreateTargetForHwnd` → `CreateVisual` → `SetContent` → `SetRoot` → `Commit`).
4. Кадр: `BeginDraw` → `Clear` (прозрачный) → `EffectManager.Update/Render` →
   `EndDraw` → `Present(0, None)`.
5. Логика запуска: `shouldRun = UserEnabled && !SystemSuspended && !(SessionLocked && PauseOnLock)`.
   При `false` окно скрывается, эффекты приостанавливаются, кадры не рисуются.

## Замечания по реализации

- В `Sources/` лежат только эталонные файлы; они не участвуют в компиляции
  (`DefaultItemExcludes`).
- Эффекты рисуются в логических единицах (DIP); рендерер задаёт `SetDpi(96, 96)`
  и масштабирует через `Transform`, поэтому «разрешение анимации» меняет размер
  буфера, а не логическую сетку.
- Значок в трее рисуется программно (DIB 32×32 + `CreateIconIndirect`), поэтому
  внешние `.ico`-файлы не нужны.
- Окно настроек использует отдельный swap chain и отдельный `ID2D1DeviceContext`,
  чтобы не делить target с оверлеем.
- Оверлей и окно настроек оба `topmost`, поэтому после подъёма оверлея
  (`ShowOverlay`) окно настроек возвращается наверх (`SettingsWindow.RaiseAboveOverlay`) —
  иначе снег рисуется поверх него.
- Диагностический лог: `%AppData%\DesktopSnowOverlay\diagnostics.log`
  (стили окна, результат `SetLayeredWindowAttributes`, HRESULT'ы DirectComposition).
  При превышении 512 КБ лог переносится в `diagnostics.log.1`.
  Для ручной проверки клик-проходимости можно задать `DSNOW_OVERLAY_VARIANT=B` или `C`
  (см. пункт 2 выше) — значения `A`/`B`/`C` читаются при запуске процесса.

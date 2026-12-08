namespace DesktopSnowOverlay.Platform;

/// <summary>
/// Диагностический лог приложения: сведения о создании DirectComposition
/// target, стилях окна и результатах вызовов Win32. Файл лежит рядом
/// с настройками (%AppData%\DesktopSnowOverlay\diagnostics.log).
/// </summary>
internal static class Diagnostics
{
    private const long MaxLogBytes = 512 * 1024;

    private static readonly object Sync = new();

    /// <summary>Дописывает строку в диагностический лог (ошибки игнорируются).</summary>
    public static void Log(string message)
    {
        try
        {
            lock (Sync)
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string directory = Path.Combine(appData, "DesktopSnowOverlay");
                Directory.CreateDirectory(directory);

                string path = Path.Combine(directory, "diagnostics.log");

                // Лог не должен расти бесконечно: при превышении лимита
                // он переносится в diagnostics.log.1.
                if (File.Exists(path) && new FileInfo(path).Length > MaxLogBytes)
                {
                    string backup = path + ".1";

                    if (File.Exists(backup))
                    {
                        File.Delete(backup);
                    }

                    File.Move(path, backup);
                }

                File.AppendAllText(
                    path,
                    $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}",
                    new System.Text.UTF8Encoding(false));
            }
        }
        catch
        {
            // Диагностика не должна превращаться в новую ошибку.
        }
    }
}

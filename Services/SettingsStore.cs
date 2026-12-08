using System.Globalization;
using System.Text;

namespace DesktopSnowOverlay.Services;

/// <summary>
/// Хранилище настроек в INI-файле %AppData%\DesktopSnowOverlay\settings.ini.
/// </summary>
internal sealed class SettingsStore
{
    internal const string GeneralSection = "General";
    internal const string SnowSection = "Snow";
    internal const string HotkeysSection = "Hotkeys";

    private readonly string _path;
    private readonly Dictionary<string, Dictionary<string, string>> _sections = new(StringComparer.OrdinalIgnoreCase);

    public SettingsStore(string path)
    {
        _path = path;
        Load();
    }

    /// <summary>Путь к файлу настроек.</summary>
    public string Path => _path;

    /// <summary>Признак «снег включён».</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Целевая частота кадров (30 или 60).</summary>
    public int TargetFPS { get; set; } = 30;

    /// <summary>Режим разрешения рендера: Auto или явный WxH.</summary>
    public string RenderResolution { get; set; } = "Auto";

    /// <summary>Останавливать ли эффект при блокировке сессии.</summary>
    public bool PauseOnLock { get; set; } = true;

    /// <summary>Плотность снега в процентах (10..500).</summary>
    public int DensityPercent { get; set; } = 100;

    /// <summary>Скорость снега в процентах (10..500).</summary>
    public int SpeedPercent { get; set; } = 100;

    /// <summary>Привязки горячих клавиш: действие → комбинация.</summary>
    public Dictionary<string, string> Hotkeys { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Читает значение из INI (с fallback).</summary>
    public string GetString(string section, string key, string fallback)
    {
        if (_sections.TryGetValue(section, out Dictionary<string, string>? values)
            && values.TryGetValue(key, out string? value)
            && !string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        return fallback;
    }

    /// <summary>Читает целое значение из INI (с fallback).</summary>
    public int GetInt(string section, string key, int fallback)
    {
        string raw = GetString(section, key, string.Empty);
        return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : fallback;
    }

    /// <summary>Читает логическое значение из INI (с fallback).</summary>
    public bool GetBool(string section, string key, bool fallback)
    {
        string raw = GetString(section, key, string.Empty);
        return raw.ToLowerInvariant() switch
        {
            "1" or "true" or "yes" or "on" => true,
            "0" or "false" or "no" or "off" => false,
            _ => fallback,
        };
    }

    /// <summary>Записывает значение в INI.</summary>
    public void Set(string section, string key, string value)
    {
        if (!_sections.TryGetValue(section, out Dictionary<string, string>? values))
        {
            values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _sections[section] = values;
        }

        values[key] = value;
    }

    /// <summary>Сбрасывает параметры снега к значениям по умолчанию.</summary>
    public void ResetSnowParameters()
    {
        DensityPercent = 100;
        SpeedPercent = 100;
        TargetFPS = 30;
        RenderResolution = "Auto";
    }

    /// <summary>Сохраняет текущее состояние в файл.</summary>
    public void Save()
    {
        Set(GeneralSection, "Enabled", Enabled ? "true" : "false");
        Set(GeneralSection, "TargetFPS", TargetFPS.ToString(CultureInfo.InvariantCulture));
        Set(GeneralSection, "RenderResolution", RenderResolution);
        Set(GeneralSection, "PauseOnLock", PauseOnLock ? "true" : "false");

        Set(SnowSection, "DensityPercent", DensityPercent.ToString(CultureInfo.InvariantCulture));
        Set(SnowSection, "SpeedPercent", SpeedPercent.ToString(CultureInfo.InvariantCulture));

        Set(HotkeysSection, "Count", Hotkeys.Count.ToString(CultureInfo.InvariantCulture));

        int index = 1;
        foreach (KeyValuePair<string, string> pair in Hotkeys)
        {
            string prefix = "Binding" + index.ToString(CultureInfo.InvariantCulture);
            Set(HotkeysSection, prefix + "Action", pair.Key);
            Set(HotkeysSection, prefix + "Binding", pair.Value);
            index++;
        }

        var builder = new StringBuilder();
        foreach (KeyValuePair<string, Dictionary<string, string>> section in _sections)
        {
            builder.Append('[').Append(section.Key).AppendLine("]");

            foreach (KeyValuePair<string, string> pair in section.Value)
            {
                builder.Append(pair.Key).Append('=').AppendLine(pair.Value);
            }

            builder.AppendLine();
        }

        string? directory = System.IO.Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(_path, builder.ToString(), new UTF8Encoding(false));
    }

    private void Load()
    {
        if (!File.Exists(_path))
        {
            return;
        }

        string currentSection = string.Empty;

        foreach (string rawLine in File.ReadAllLines(_path))
        {
            string line = rawLine.Trim().TrimStart('﻿');

            if (line.Length == 0 || line[0] == ';' || line[0] == '#')
            {
                continue;
            }

            if (line[0] == '[' && line[^1] == ']')
            {
                currentSection = line[1..^1].Trim();
                if (!_sections.ContainsKey(currentSection))
                {
                    _sections[currentSection] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                }

                continue;
            }

            int separator = line.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            string key = line[..separator].Trim();
            string value = line[(separator + 1)..].Trim();

            if (!_sections.TryGetValue(currentSection, out Dictionary<string, string>? values))
            {
                values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                _sections[currentSection] = values;
            }

            values[key] = value;
        }

        Enabled = GetBool(GeneralSection, "Enabled", Enabled);
        TargetFPS = GetInt(GeneralSection, "TargetFPS", TargetFPS);
        RenderResolution = GetString(GeneralSection, "RenderResolution", RenderResolution);
        PauseOnLock = GetBool(GeneralSection, "PauseOnLock", PauseOnLock);

        DensityPercent = GetInt(SnowSection, "DensityPercent", DensityPercent);
        SpeedPercent = GetInt(SnowSection, "SpeedPercent", SpeedPercent);

        int count = GetInt(HotkeysSection, "Count", 0);
        for (int i = 1; i <= count; i++)
        {
            string prefix = "Binding" + i.ToString(CultureInfo.InvariantCulture);
            string action = GetString(HotkeysSection, prefix + "Action", string.Empty);
            string binding = GetString(HotkeysSection, prefix + "Binding", string.Empty);

            if (action.Length > 0 && binding.Length > 0)
            {
                Hotkeys[action] = binding;
            }
        }
    }
}


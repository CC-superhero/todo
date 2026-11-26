using System.IO;
using System.Text.Json;

namespace TodoDeskWpf;

public static class SettingsStorage
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private static string DataPath => Path.Combine(AppContext.BaseDirectory, "ui-settings.json");

    public static async Task<UiSettings> LoadAsync()
    {
        if (!File.Exists(DataPath))
        {
            return UiSettings.CreateDefault();
        }

        try
        {
            await using FileStream stream = File.OpenRead(DataPath);
            var settings = await JsonSerializer.DeserializeAsync<UiSettings>(stream, JsonOptions);
            return Normalize(settings);
        }
        catch
        {
            return UiSettings.CreateDefault();
        }
    }

    public static async Task SaveAsync(UiSettings settings)
    {
        await using FileStream stream = File.Create(DataPath);
        await JsonSerializer.SerializeAsync(stream, Normalize(settings), JsonOptions);
    }

    private static UiSettings Normalize(UiSettings? settings)
    {
        settings ??= UiSettings.CreateDefault();

        settings.BackgroundColorHex = NormalizeColorHex(settings.BackgroundColorHex, UiSettings.DefaultBackgroundColorHex);
        settings.FontColorHex = NormalizeColorHex(settings.FontColorHex, UiSettings.DefaultFontColorHex);
        settings.BackgroundOpacityPercent = Math.Clamp(settings.BackgroundOpacityPercent, 15, 100);

        return settings;
    }

    private static string NormalizeColorHex(string? value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        string normalized = value.Trim().ToUpperInvariant();
        if (!normalized.StartsWith('#'))
        {
            normalized = $"#{normalized}";
        }

        return normalized.Length == 7 ? normalized : fallback;
    }
}

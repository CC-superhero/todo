namespace TodoDeskWpf;

public sealed class UiSettings
{
    public const string DefaultBackgroundColorHex = "#16202A";
    public const double DefaultBackgroundOpacityPercent = 78;
    public const string DefaultFontColorHex = "#F4FAFF";

    public string BackgroundColorHex { get; set; } = DefaultBackgroundColorHex;

    public double BackgroundOpacityPercent { get; set; } = DefaultBackgroundOpacityPercent;

    public string FontColorHex { get; set; } = DefaultFontColorHex;

    public bool LaunchAtStartup { get; set; }

    public static UiSettings CreateDefault() => new();
}

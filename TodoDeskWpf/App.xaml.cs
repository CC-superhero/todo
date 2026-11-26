using System.Windows;
using System.Windows.Media;

namespace TodoDeskWpf;

public partial class App : Application
{
    private static readonly string[] ThemeBrushKeys =
    [
        "WindowTextBrush",
        "SecondaryTextBrush",
        "MutedTextBrush",
        "PanelBrush",
        "PanelBorderBrush",
        "SidebarBrush",
        "ChipBrush",
        "ChipSelectedBrush",
        "TaskCardBrush",
        "TaskDoneBrush",
        "TaskBorderBrush",
        "InputBorderBrush",
        "AccentOutlineBrush",
        "HitAreaBrush",
        "HitAreaHoverBrush",
        "ScrollThumbBrush",
        "ScrollThumbHoverBrush",
    ];

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        EnsureMutableThemeBrushes();

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }

    private void EnsureMutableThemeBrushes()
    {
        foreach (string key in ThemeBrushKeys)
        {
            if (Resources[key] is SolidColorBrush brush)
            {
                Resources[key] = brush.CloneCurrentValue();
            }
        }
    }
}

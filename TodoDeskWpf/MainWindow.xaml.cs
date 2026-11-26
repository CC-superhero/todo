using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Threading;

namespace TodoDeskWpf;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private const string DefaultCategoryWhenShowingAll = "work";
    private const int WmKeyDown = 0x0100;
    private const int WmSysKeyDown = 0x0104;
    private const int VkEscape = 0x1B;
    private const int WmPowerBroadcast = 0x0218;
    private const int PbtResumeAutomatic = 0x0012;
    private const int PbtResumeSuspend = 0x0007;
    private const int SwRestore = 9;
    private static readonly RoutedCommand CloseWindowCommand = new();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr SetFocus(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    private readonly ObservableCollection<TodoItem> _tasks = [];
    private readonly CollectionViewSource _taskViewSource = new();
    private readonly DispatcherTimer _feedbackTimer = new();
    private readonly DispatcherTimer _settingsSaveTimer = new();
    private readonly DispatcherTimer _smoothScrollTimer = new();
    private readonly DispatcherTimer _resumeRecoveryTimer = new();
    private ScrollViewer? _taskListScrollViewer;
    private HwndSource? _windowSource;
    private int _resumeRecoveryAttempts;
    private double _targetScrollOffset;
    private string _selectedCategory = "all";
    private string _newTaskText = string.Empty;
    private string? _statusOverride;
    private UiSettings _settings = UiSettings.CreateDefault();
    private string _backgroundColorHex = UiSettings.DefaultBackgroundColorHex;
    private double _backgroundOpacityPercent = UiSettings.DefaultBackgroundOpacityPercent;
    private string _fontColorHex = UiSettings.DefaultFontColorHex;
    private bool _launchAtStartup;
    private bool _isSettingsOpen;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;

        Categories =
        [
            new CategoryOption { Key = "all", Label = "全部", AccentBrush = CreateBrush("#45B4FF"), IsSelected = true },
            new CategoryOption { Key = "work", Label = "工作", AccentBrush = CreateBrush("#FFBE63") },
            new CategoryOption { Key = "life", Label = "生活", AccentBrush = CreateBrush("#68D79D") },
        ];

        _taskViewSource.Source = _tasks;
        _taskViewSource.SortDescriptions.Add(new SortDescription(nameof(TodoItem.IsDone), ListSortDirection.Ascending));
        _taskViewSource.Filter += ApplyTaskFilter;

        _feedbackTimer.Interval = TimeSpan.FromSeconds(2);
        _feedbackTimer.Tick += FeedbackTimer_Tick;

        _settingsSaveTimer.Interval = TimeSpan.FromMilliseconds(320);
        _settingsSaveTimer.Tick += SettingsSaveTimer_Tick;

        _smoothScrollTimer.Interval = TimeSpan.FromMilliseconds(16);
        _smoothScrollTimer.Tick += SmoothScrollTimer_Tick;

        _resumeRecoveryTimer.Interval = TimeSpan.FromMilliseconds(100);
        _resumeRecoveryTimer.Tick += ResumeRecoveryTimer_Tick;

        CommandBindings.Add(new CommandBinding(CloseWindowCommand, CloseWindowCommand_Executed));
        InputBindings.Add(new KeyBinding(CloseWindowCommand, new KeyGesture(Key.Escape)));

        Loaded += MainWindow_Loaded;
        ContentRendered += MainWindow_ContentRendered;
        SourceInitialized += MainWindow_SourceInitialized;
        Activated += MainWindow_Activated;
        Closing += MainWindow_Closing;
        PreviewKeyDown += MainWindow_PreviewKeyDown;
        SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;
        SystemEvents.SessionSwitch += SystemEvents_SessionSwitch;
    }

    public ObservableCollection<CategoryOption> Categories { get; }

    public ICollectionView VisibleTasks => _taskViewSource.View;

    public string BackgroundColorHex
    {
        get => _backgroundColorHex;
        set
        {
            if (_backgroundColorHex == value)
            {
                return;
            }

            _backgroundColorHex = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedBackgroundBrush));
        }
    }

    public double BackgroundOpacityPercent
    {
        get => _backgroundOpacityPercent;
        set
        {
            double clamped = Math.Clamp(Math.Round(value), 15, 100);
            if (Math.Abs(_backgroundOpacityPercent - clamped) < 0.01)
            {
                return;
            }

            _backgroundOpacityPercent = clamped;
            _settings.BackgroundOpacityPercent = clamped;
            ApplyAppearanceSettings();
            QueueSettingsSave();
            OnPropertyChanged();
            OnPropertyChanged(nameof(OpacityDisplayText));
        }
    }

    public string FontColorHex
    {
        get => _fontColorHex;
        set
        {
            if (_fontColorHex == value)
            {
                return;
            }

            _fontColorHex = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedFontBrush));
        }
    }

    public bool LaunchAtStartup
    {
        get => _launchAtStartup;
        set
        {
            if (_launchAtStartup == value)
            {
                return;
            }

            _launchAtStartup = value;
            OnPropertyChanged();
        }
    }

    public bool IsSettingsOpen
    {
        get => _isSettingsOpen;
        set
        {
            if (_isSettingsOpen == value)
            {
                return;
            }

            _isSettingsOpen = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SettingsPanelVisibility));
        }
    }

    public string NewTaskText
    {
        get => _newTaskText;
        set
        {
            if (_newTaskText == value)
            {
                return;
            }

            _newTaskText = value;
            OnPropertyChanged();
        }
    }

    public string SelectedCategoryHint => _selectedCategory == "all"
        ? "当前显示全部事项，新建任务默认归到工作"
        : $"当前分类：{GetCategoryLabel(_selectedCategory)}，新建任务会自动归到这里";

    public string OpacityDisplayText => $"{Math.Round(BackgroundOpacityPercent)}%";

    public Brush SelectedBackgroundBrush => CreateBrush(BackgroundColorHex);

    public Brush SelectedFontBrush => CreateBrush(FontColorHex);

    public Visibility SettingsPanelVisibility => IsSettingsOpen ? Visibility.Visible : Visibility.Collapsed;

    public string StatusText
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(_statusOverride))
            {
                return _statusOverride;
            }

            int done = _tasks.Count(task => task.IsDone);
            int pending = _tasks.Count - done;
            return $"待完成 {pending} 项，已完成 {done} 项";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadSettingsAsync();

        var storedTasks = await TaskStorage.LoadAsync();
        foreach (var task in storedTasks)
        {
            task.Category = NormalizeCategory(task.Category);
            _tasks.Add(task);
        }

        RefreshUi();
        AttachTaskListScrollViewer();
        RestoreKeyboardFocus();
    }

    private void MainWindow_ContentRendered(object? sender, EventArgs e)
    {
        SnapToTopRight();
    }

    private void MainWindow_SourceInitialized(object? sender, EventArgs e)
    {
        _windowSource = PresentationSource.FromVisual(this) as HwndSource;
        _windowSource?.AddHook(MainWindowHwndHook);
    }

    private void MainWindow_Activated(object? sender, EventArgs e)
    {
        RestoreKeyboardFocus();
    }

    private async void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;
        SystemEvents.SessionSwitch -= SystemEvents_SessionSwitch;
        _settingsSaveTimer.Stop();
        _resumeRecoveryTimer.Stop();
        _windowSource?.RemoveHook(MainWindowHwndHook);
        await SaveTasksAsync();
        await SaveSettingsAsync();
    }

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            CloseByEscape();
            e.Handled = true;
        }
    }

    private void HeaderDrag_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void CategoryButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Primitives.ToggleButton button ||
            button.Tag is not string key)
        {
            return;
        }

        _selectedCategory = NormalizeSelection(key);
        foreach (var category in Categories)
        {
            category.IsSelected = category.Key == _selectedCategory;
        }

        RefreshUi();
    }

    private async void AddTask_Click(object sender, RoutedEventArgs e)
    {
        await AddTaskAsync();
    }

    private async void TaskInputBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await AddTaskAsync();
        }
    }

    private async Task AddTaskAsync()
    {
        string text = NewTaskText.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        string targetCategory = _selectedCategory == "all" ? DefaultCategoryWhenShowingAll : _selectedCategory;
        _tasks.Insert(0, new TodoItem
        {
            Text = text,
            Category = targetCategory,
            IsDone = false,
            CreatedAt = DateTime.Now,
        });

        NewTaskText = string.Empty;
        RefreshUi();
        await SaveTasksAsync();
        RestoreKeyboardFocus();
    }

    private async void ToggleTask_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.Tag is TodoItem item)
        {
            await ToggleTaskAsync(item);
        }
    }

    private async void DeleteTask_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.Tag is TodoItem item)
        {
            _tasks.Remove(item);
            RefreshUi();
            await SaveTasksAsync();
        }
    }

    private async void TaskListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (TaskListBox.SelectedItem is TodoItem item)
        {
            await ToggleTaskAsync(item);
        }
    }

    private async Task ToggleTaskAsync(TodoItem item)
    {
        int oldIndex = _tasks.IndexOf(item);
        if (oldIndex < 0)
        {
            return;
        }

        _tasks.RemoveAt(oldIndex);
        item.IsDone = !item.IsDone;
        if (item.IsDone)
        {
            _tasks.Add(item);
        }
        else
        {
            _tasks.Insert(0, item);
        }

        RefreshUi();
        await SaveTasksAsync();
    }

    private async void ClearCompleted_Click(object sender, MouseButtonEventArgs e)
    {
        var completed = _tasks.Where(task => task.IsDone).ToList();
        foreach (var item in completed)
        {
            _tasks.Remove(item);
        }

        RefreshUi();
        await SaveTasksAsync();
        ShowFeedback(completed.Count > 0 ? "已清理完成项" : "没有可清理的完成项");
    }

    private void SnapTopRight_Click(object sender, RoutedEventArgs e)
    {
        SnapToTopRight();
        ShowFeedback("已吸附到右上角");
    }

    private void CloseWindowCommand_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        CloseByEscape();
        e.Handled = true;
    }

    private void SystemEvents_PowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            ScheduleResumeRecovery();
        }
    }

    private void SystemEvents_SessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionUnlock)
        {
            ScheduleResumeRecovery();
        }
    }

    private IntPtr MainWindowHwndHook(
        IntPtr hwnd,
        int message,
        IntPtr wParam,
        IntPtr lParam,
        ref bool handled)
    {
        if ((message == WmKeyDown || message == WmSysKeyDown) && wParam.ToInt32() == VkEscape)
        {
            Dispatcher.BeginInvoke(CloseByEscape, DispatcherPriority.Input);
            handled = true;
        }
        else if (message == WmPowerBroadcast &&
                 (wParam.ToInt32() == PbtResumeAutomatic || wParam.ToInt32() == PbtResumeSuspend))
        {
            ScheduleResumeRecovery();
        }

        return IntPtr.Zero;
    }

    private void ScheduleResumeRecovery()
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
        {
            return;
        }

        Dispatcher.BeginInvoke(new Action(() =>
        {
            _resumeRecoveryAttempts = 0;
            _resumeRecoveryTimer.Stop();
            _resumeRecoveryTimer.Start();
            RecoverAfterResume();
        }), DispatcherPriority.Send);
    }

    private void ResumeRecoveryTimer_Tick(object? sender, EventArgs e)
    {
        RecoverAfterResume();
    }

    private void RecoverAfterResume()
    {
        if (!IsVisible)
        {
            _resumeRecoveryTimer.Stop();
            return;
        }

        SnapToTopRight();
        EnsureWindowActivated();
        RestoreKeyboardFocus();

        _resumeRecoveryAttempts++;
        if ((IsActive && Keyboard.FocusedElement is not null) || _resumeRecoveryAttempts >= 30)
        {
            _resumeRecoveryTimer.Stop();
        }
    }

    private void EnsureWindowActivated()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Show();
        Activate();
        Focus();

        IntPtr handle = new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero)
        {
            ShowWindow(handle, SwRestore);
            SetForegroundWindow(handle);
            SetFocus(handle);
        }
    }

    private void RestoreKeyboardFocus()
    {
        if (!IsVisible)
        {
            return;
        }

        if (IsSettingsOpen)
        {
            Keyboard.Focus(this);
            return;
        }

        if (TaskInputBox.IsVisible && TaskInputBox.IsEnabled)
        {
            TaskInputBox.Focus();
            Keyboard.Focus(TaskInputBox);
            return;
        }

        Keyboard.Focus(this);
    }

    private void CloseByEscape()
    {
        if (IsSettingsOpen)
        {
            IsSettingsOpen = false;
            RestoreKeyboardFocus();
            return;
        }

        Close();
    }

    private void SnapToTopRight()
    {
        const int marginX = 18;
        const int marginY = 14;
        double windowWidth = ActualWidth > 0 ? ActualWidth : Width;
        Left = SystemParameters.WorkArea.Right - windowWidth - marginX;
        Top = SystemParameters.WorkArea.Top + marginY;
    }

    private void ApplyTaskFilter(object sender, FilterEventArgs e)
    {
        if (e.Item is not TodoItem task)
        {
            e.Accepted = false;
            return;
        }

        string category = NormalizeCategory(task.Category);
        e.Accepted = _selectedCategory == "all" || category == _selectedCategory;
    }

    private void RefreshUi()
    {
        _taskViewSource.View.Refresh();
        if (_taskListScrollViewer is not null)
        {
            _targetScrollOffset = Math.Min(_targetScrollOffset, _taskListScrollViewer.ScrollableHeight);
        }
        OnPropertyChanged(nameof(SelectedCategoryHint));
        OnPropertyChanged(nameof(StatusText));
    }

    private void TaskListBox_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        AttachTaskListScrollViewer();
        if (_taskListScrollViewer is null)
        {
            return;
        }

        e.Handled = true;
        double nextOffset = _targetScrollOffset - (e.Delta * 0.35);
        _targetScrollOffset = Math.Clamp(nextOffset, 0, _taskListScrollViewer.ScrollableHeight);
        if (!_smoothScrollTimer.IsEnabled)
        {
            _smoothScrollTimer.Start();
        }
    }

    private async Task SaveTasksAsync()
    {
        await TaskStorage.SaveAsync(_tasks);
    }

    private async Task LoadSettingsAsync()
    {
        _settings = await SettingsStorage.LoadAsync();
        _settings.LaunchAtStartup = StartupManager.IsEnabled();

        _backgroundColorHex = _settings.BackgroundColorHex;
        _backgroundOpacityPercent = _settings.BackgroundOpacityPercent;
        _fontColorHex = _settings.FontColorHex;
        _launchAtStartup = _settings.LaunchAtStartup;

        OnPropertyChanged(nameof(BackgroundColorHex));
        OnPropertyChanged(nameof(BackgroundOpacityPercent));
        OnPropertyChanged(nameof(FontColorHex));
        OnPropertyChanged(nameof(LaunchAtStartup));
        OnPropertyChanged(nameof(OpacityDisplayText));

        ApplyAppearanceSettings();
    }

    private async Task SaveSettingsAsync()
    {
        await SettingsStorage.SaveAsync(_settings);
    }

    private void QueueSettingsSave()
    {
        _settingsSaveTimer.Stop();
        _settingsSaveTimer.Start();
    }

    private async void SettingsSaveTimer_Tick(object? sender, EventArgs e)
    {
        _settingsSaveTimer.Stop();
        await SaveSettingsAsync();
    }

    private void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        IsSettingsOpen = true;
    }

    private void CloseSettings_Click(object sender, RoutedEventArgs e)
    {
        IsSettingsOpen = false;
        RestoreKeyboardFocus();
    }

    private void OpenBackgroundColorPicker_Click(object sender, RoutedEventArgs e)
    {
        var picker = new ColorPickerWindow("选取背景颜色", BackgroundColorHex)
        {
            Owner = this,
        };

        if (picker.ShowDialog() == true)
        {
            SelectBackgroundColor(picker.SelectedHexCode, showFeedback: true);
        }

        RestoreKeyboardFocus();
    }

    private void OpenFontColorPicker_Click(object sender, RoutedEventArgs e)
    {
        var picker = new ColorPickerWindow("选取字体颜色", FontColorHex)
        {
            Owner = this,
        };

        if (picker.ShowDialog() == true)
        {
            SelectFontColor(picker.SelectedHexCode, showFeedback: true);
        }

        RestoreKeyboardFocus();
    }

    private void LaunchAtStartup_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            StartupManager.SetEnabled(LaunchAtStartup);
            _settings.LaunchAtStartup = LaunchAtStartup;
            QueueSettingsSave();
            ShowFeedback(LaunchAtStartup ? "已开启开机自启" : "已关闭开机自启");
        }
        catch
        {
            LaunchAtStartup = StartupManager.IsEnabled();
            _settings.LaunchAtStartup = LaunchAtStartup;
            ShowFeedback("开机自启设置失败");
        }
    }

    private void ResetAppearance_Click(object sender, RoutedEventArgs e)
    {
        SelectBackgroundColor(UiSettings.DefaultBackgroundColorHex, showFeedback: false);
        _settings.BackgroundOpacityPercent = UiSettings.DefaultBackgroundOpacityPercent;
        BackgroundOpacityPercent = _settings.BackgroundOpacityPercent;
        SelectFontColor(UiSettings.DefaultFontColorHex, showFeedback: false);
        ShowFeedback("已恢复默认外观");
    }

    private void SelectBackgroundColor(string hexCode, bool showFeedback)
    {
        if (!TryNormalizeColorHex(hexCode, out string normalized, out _))
        {
            if (showFeedback)
            {
                ShowFeedback("背景颜色不可用");
            }

            return;
        }

        BackgroundColorHex = normalized;
        _settings.BackgroundColorHex = normalized;
        ApplyAppearanceSettings();
        QueueSettingsSave();

        if (showFeedback)
        {
            ShowFeedback($"背景色已切换为 {normalized}");
        }
    }

    private void SelectFontColor(string hexCode, bool showFeedback)
    {
        if (!TryNormalizeColorHex(hexCode, out string normalized, out _))
        {
            if (showFeedback)
            {
                ShowFeedback("字体颜色不可用");
            }

            return;
        }

        FontColorHex = normalized;
        _settings.FontColorHex = normalized;
        ApplyAppearanceSettings();
        QueueSettingsSave();

        if (showFeedback)
        {
            ShowFeedback($"字体色已切换为 {normalized}");
        }
    }

    private static string NormalizeSelection(string? key) => key switch
    {
        "all" => "all",
        "work" => "work",
        "life" => "life",
        _ => "all",
    };

    private static string NormalizeCategory(string? key) => key switch
    {
        "work" => "work",
        "life" => "life",
        _ => "life",
    };

    private static string GetCategoryLabel(string key) => key switch
    {
        "all" => "全部",
        "work" => "工作",
        _ => "生活",
    };

    private static SolidColorBrush CreateBrush(string hex)
    {
        return (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
    }

    private void ApplyAppearanceSettings()
    {
        if (!TryNormalizeColorHex(_settings.BackgroundColorHex, out _, out Color backgroundColor))
        {
            backgroundColor = (Color)ColorConverter.ConvertFromString(UiSettings.DefaultBackgroundColorHex)!;
        }

        if (!TryNormalizeColorHex(_settings.FontColorHex, out _, out Color fontColor))
        {
            fontColor = (Color)ColorConverter.ConvertFromString(UiSettings.DefaultFontColorHex)!;
        }

        double panelOpacity = Math.Clamp(_settings.BackgroundOpacityPercent / 100.0, 0.15, 1.0);

        SetBrushColor("WindowTextBrush", WithAlpha(fontColor, 1.0));
        SetBrushColor("SecondaryTextBrush", WithAlpha(fontColor, 0.86));
        SetBrushColor("MutedTextBrush", WithAlpha(fontColor, 0.68));

        SetBrushColor("PanelBrush", WithAlpha(backgroundColor, panelOpacity));
        SetBrushColor("SidebarBrush", WithAlpha(backgroundColor, Math.Min(1.0, panelOpacity * 0.92)));
        SetBrushColor("ChipBrush", WithAlpha(Blend(backgroundColor, Colors.White, 0.04), Math.Min(1.0, 0.10 + (panelOpacity * 0.48))));
        SetBrushColor("ChipSelectedBrush", WithAlpha(Blend(backgroundColor, Colors.White, 0.10), Math.Min(1.0, 0.16 + (panelOpacity * 0.56))));
        SetBrushColor("TaskCardBrush", WithAlpha(Blend(backgroundColor, Colors.White, 0.03), Math.Min(1.0, 0.12 + (panelOpacity * 0.46))));
        SetBrushColor("TaskDoneBrush", WithAlpha(backgroundColor, Math.Min(1.0, 0.08 + (panelOpacity * 0.34))));
        SetBrushColor("HitAreaBrush", WithAlpha(Blend(backgroundColor, Colors.White, 0.02), Math.Min(1.0, 0.10 + (panelOpacity * 0.40))));
        SetBrushColor("HitAreaHoverBrush", WithAlpha(Blend(backgroundColor, Colors.White, 0.08), Math.Min(1.0, 0.18 + (panelOpacity * 0.44))));
        SetBrushColor("PanelBorderBrush", WithAlpha(fontColor, Math.Min(1.0, 0.24 + (panelOpacity * 0.28))));
        SetBrushColor("TaskBorderBrush", WithAlpha(fontColor, Math.Min(1.0, 0.16 + (panelOpacity * 0.24))));
        SetBrushColor("InputBorderBrush", WithAlpha(fontColor, Math.Min(1.0, 0.24 + (panelOpacity * 0.26))));
        SetBrushColor("ScrollThumbBrush", WithAlpha(fontColor, 0.18));
        SetBrushColor("ScrollThumbHoverBrush", WithAlpha(fontColor, 0.30));
    }

    private static bool TryNormalizeColorHex(string? value, out string normalized, out Color color)
    {
        normalized = string.Empty;
        color = Colors.Transparent;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        normalized = value.Trim().ToUpperInvariant();
        if (!normalized.StartsWith('#'))
        {
            normalized = $"#{normalized}";
        }

        if (normalized.Length != 7)
        {
            return false;
        }

        try
        {
            color = (Color)ColorConverter.ConvertFromString(normalized)!;
            return true;
        }
        catch
        {
            normalized = string.Empty;
            color = Colors.Transparent;
            return false;
        }
    }

    private static Color WithAlpha(Color color, double opacity)
    {
        return Color.FromArgb((byte)Math.Round(Math.Clamp(opacity, 0, 1) * 255), color.R, color.G, color.B);
    }

    private static Color Blend(Color from, Color to, double amount)
    {
        double clamped = Math.Clamp(amount, 0, 1);
        return Color.FromRgb(
            (byte)Math.Round(from.R + ((to.R - from.R) * clamped)),
            (byte)Math.Round(from.G + ((to.G - from.G) * clamped)),
            (byte)Math.Round(from.B + ((to.B - from.B) * clamped)));
    }

    private static void SetBrushColor(string resourceKey, Color color)
    {
        Application.Current.Resources[resourceKey] = new SolidColorBrush(color);
    }

    private void ShowFeedback(string text)
    {
        _statusOverride = text;
        _feedbackTimer.Stop();
        _feedbackTimer.Start();
        OnPropertyChanged(nameof(StatusText));
    }

    private void FeedbackTimer_Tick(object? sender, EventArgs e)
    {
        _feedbackTimer.Stop();
        _statusOverride = null;
        OnPropertyChanged(nameof(StatusText));
    }

    private void SmoothScrollTimer_Tick(object? sender, EventArgs e)
    {
        if (_taskListScrollViewer is null)
        {
            _smoothScrollTimer.Stop();
            return;
        }

        double currentOffset = _taskListScrollViewer.VerticalOffset;
        double delta = _targetScrollOffset - currentOffset;
        if (Math.Abs(delta) < 0.5)
        {
            _taskListScrollViewer.ScrollToVerticalOffset(_targetScrollOffset);
            _smoothScrollTimer.Stop();
            return;
        }

        _taskListScrollViewer.ScrollToVerticalOffset(currentOffset + (delta * 0.28));
    }

    private void AttachTaskListScrollViewer()
    {
        _taskListScrollViewer ??= FindDescendant<ScrollViewer>(TaskListBox);
        if (_taskListScrollViewer is not null && _targetScrollOffset <= 0)
        {
            _targetScrollOffset = _taskListScrollViewer.VerticalOffset;
        }
    }

    private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            if (child is T match)
            {
                return match;
            }

            T? nested = FindDescendant<T>(child);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

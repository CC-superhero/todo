using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace TodoDeskWpf;

public partial class ColorPickerWindow : Window, INotifyPropertyChanged
{
    private const double ColorPlaneSize = 100;
    private const double MarkerSize = 12;
    private const double LabelWidth = 50;
    private const double LabelHeight = 22;

    private bool _isDraggingOnPlane;
    private double _hueRatio = 0.58;
    private double _whitenessRatio = 0.20;
    private double _brightnessPercent = 100;
    private string _selectedHexCode = "#4A90E2";
    private string _selectionLabel = "#4A90E2";
    private Brush _previewBrush = Brushes.Black;
    private Brush _valueSliderBrush = Brushes.Black;
    private double _selectionMarkerLeft;
    private double _selectionMarkerTop;
    private double _selectionLabelLeft;
    private double _selectionLabelTop;

    public ColorPickerWindow(string dialogTitle, string initialHexCode)
    {
        InitializeComponent();
        DataContext = this;
        DialogTitle = dialogTitle;
        LoadFromHex(initialHexCode);
    }

    public string DialogTitle { get; }

    public string SelectedHexCode
    {
        get => _selectedHexCode;
        private set
        {
            if (_selectedHexCode == value)
            {
                return;
            }

            _selectedHexCode = value;
            OnPropertyChanged();
        }
    }

    public string SelectionLabel
    {
        get => _selectionLabel;
        private set
        {
            if (_selectionLabel == value)
            {
                return;
            }

            _selectionLabel = value;
            OnPropertyChanged();
        }
    }

    public Brush PreviewBrush
    {
        get => _previewBrush;
        private set
        {
            _previewBrush = value;
            OnPropertyChanged();
        }
    }

    public Brush ValueSliderBrush
    {
        get => _valueSliderBrush;
        private set
        {
            _valueSliderBrush = value;
            OnPropertyChanged();
        }
    }

    public double BrightnessPercent
    {
        get => _brightnessPercent;
        set
        {
            double clamped = Math.Clamp(value, 0, 100);
            if (Math.Abs(_brightnessPercent - clamped) < 0.01)
            {
                return;
            }

            _brightnessPercent = clamped;
            OnPropertyChanged();
            RefreshPreview();
        }
    }

    public double SelectionMarkerLeft
    {
        get => _selectionMarkerLeft;
        private set
        {
            _selectionMarkerLeft = value;
            OnPropertyChanged();
        }
    }

    public double SelectionMarkerTop
    {
        get => _selectionMarkerTop;
        private set
        {
            _selectionMarkerTop = value;
            OnPropertyChanged();
        }
    }

    public double SelectionLabelLeft
    {
        get => _selectionLabelLeft;
        private set
        {
            _selectionLabelLeft = value;
            OnPropertyChanged();
        }
    }

    public double SelectionLabelTop
    {
        get => _selectionLabelTop;
        private set
        {
            _selectionLabelTop = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void ColorPlaneCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _isDraggingOnPlane = true;
        ColorPlaneCanvas.CaptureMouse();
        UpdateFromPlanePoint(e.GetPosition(ColorPlaneCanvas));
    }

    private void ColorPlaneCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDraggingOnPlane)
        {
            return;
        }

        UpdateFromPlanePoint(e.GetPosition(ColorPlaneCanvas));
    }

    private void ColorPlaneCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _isDraggingOnPlane = false;
        ColorPlaneCanvas.ReleaseMouseCapture();
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void LoadFromHex(string hexCode)
    {
        if (!TryParseColor(hexCode, out Color selectedColor))
        {
            selectedColor = (Color)ColorConverter.ConvertFromString("#4A90E2")!;
        }

        SetPickerStateFromColor(selectedColor);
        RefreshPreview();
    }

    private void UpdateFromPlanePoint(Point point)
    {
        _hueRatio = Math.Clamp(point.X / ColorPlaneSize, 0, 1);
        _whitenessRatio = Math.Clamp(point.Y / ColorPlaneSize, 0, 1);
        RefreshPreview();
    }

    private void RefreshPreview()
    {
        Color planeColor = GetPlaneColor();
        Color finalColor = Blend(Colors.Black, planeColor, BrightnessPercent / 100.0);

        SelectedHexCode = ToHex(finalColor);
        SelectionLabel = SelectedHexCode == "#000000" ? "黑色" : SelectedHexCode[1..];
        PreviewBrush = new SolidColorBrush(finalColor);
        ValueSliderBrush = new LinearGradientBrush(Colors.Black, planeColor, new Point(0, 0.5), new Point(1, 0.5));

        double markerX = (_hueRatio * ColorPlaneSize) - (MarkerSize / 2);
        double markerY = (_whitenessRatio * ColorPlaneSize) - (MarkerSize / 2);

        SelectionMarkerLeft = Math.Clamp(markerX, 0, ColorPlaneSize - MarkerSize);
        SelectionMarkerTop = Math.Clamp(markerY, 0, ColorPlaneSize - MarkerSize);
        SelectionLabelLeft = Math.Clamp(markerX - 10, 0, ColorPlaneSize - LabelWidth);
        SelectionLabelTop = Math.Clamp(markerY - 26, 0, ColorPlaneSize - LabelHeight);
    }

    private Color GetPlaneColor()
    {
        Color hueColor = ColorFromHue(_hueRatio);
        return Blend(hueColor, Colors.White, _whitenessRatio);
    }

    private void SetPickerStateFromColor(Color color)
    {
        double red = color.R / 255.0;
        double green = color.G / 255.0;
        double blue = color.B / 255.0;

        double brightness = Math.Max(red, Math.Max(green, blue));
        BrightnessPercent = brightness * 100.0;

        if (brightness <= 0.0001)
        {
            _hueRatio = 0.58;
            _whitenessRatio = 0.20;
            return;
        }

        double normalizedRed = red / brightness;
        double normalizedGreen = green / brightness;
        double normalizedBlue = blue / brightness;

        double whiteness = Math.Min(normalizedRed, Math.Min(normalizedGreen, normalizedBlue));
        _whitenessRatio = whiteness;

        if (whiteness >= 0.999)
        {
            _hueRatio = 0;
            return;
        }

        double scale = 1.0 - whiteness;
        double pureRed = (normalizedRed - whiteness) / scale;
        double pureGreen = (normalizedGreen - whiteness) / scale;
        double pureBlue = (normalizedBlue - whiteness) / scale;

        _hueRatio = HueFromRgb(
            Math.Clamp(pureRed, 0, 1),
            Math.Clamp(pureGreen, 0, 1),
            Math.Clamp(pureBlue, 0, 1)) / 360.0;
    }

    private static Color ColorFromHue(double hueRatio)
    {
        double hue = (Math.Clamp(hueRatio, 0, 1) * 360.0) % 360.0;
        double chroma = 1.0;
        double second = chroma * (1 - Math.Abs(((hue / 60.0) % 2) - 1));

        double red;
        double green;
        double blue;

        if (hue < 60)
        {
            red = chroma;
            green = second;
            blue = 0;
        }
        else if (hue < 120)
        {
            red = second;
            green = chroma;
            blue = 0;
        }
        else if (hue < 180)
        {
            red = 0;
            green = chroma;
            blue = second;
        }
        else if (hue < 240)
        {
            red = 0;
            green = second;
            blue = chroma;
        }
        else if (hue < 300)
        {
            red = second;
            green = 0;
            blue = chroma;
        }
        else
        {
            red = chroma;
            green = 0;
            blue = second;
        }

        return Color.FromRgb(
            (byte)Math.Round(red * 255),
            (byte)Math.Round(green * 255),
            (byte)Math.Round(blue * 255));
    }

    private static double HueFromRgb(double red, double green, double blue)
    {
        double max = Math.Max(red, Math.Max(green, blue));
        double min = Math.Min(red, Math.Min(green, blue));
        double delta = max - min;

        if (delta <= 0.0001)
        {
            return 0;
        }

        double hue = max switch
        {
            var value when Math.Abs(value - red) < 0.0001 => 60 * (((green - blue) / delta) % 6),
            var value when Math.Abs(value - green) < 0.0001 => 60 * (((blue - red) / delta) + 2),
            _ => 60 * (((red - green) / delta) + 4),
        };

        return hue < 0 ? hue + 360 : hue;
    }

    private static Color Blend(Color from, Color to, double amount)
    {
        double ratio = Math.Clamp(amount, 0, 1);
        return Color.FromRgb(
            (byte)Math.Round(from.R + ((to.R - from.R) * ratio)),
            (byte)Math.Round(from.G + ((to.G - from.G) * ratio)),
            (byte)Math.Round(from.B + ((to.B - from.B) * ratio)));
    }

    private static string ToHex(Color color)
    {
        return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    }

    private static bool TryParseColor(string? value, out Color color)
    {
        color = Colors.Transparent;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        try
        {
            color = (Color)ColorConverter.ConvertFromString(value.Trim())!;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

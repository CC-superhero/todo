using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace TodoDeskWpf;

public sealed class CategoryOption : INotifyPropertyChanged
{
    private bool _isSelected;

    public required string Key { get; init; }

    public required string Label { get; init; }

    public required Brush AccentBrush { get; init; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
            {
                return;
            }

            _isSelected = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using System.Windows.Media;

namespace TodoDeskWpf;

public sealed class TodoItem : INotifyPropertyChanged
{
    private string _text = string.Empty;
    private bool _isDone;
    private string _category = "life";
    private DateTime? _createdAt;

    public string Text
    {
        get => _text;
        set
        {
            if (_text == value)
            {
                return;
            }

            _text = value;
            OnPropertyChanged();
        }
    }

    public bool IsDone
    {
        get => _isDone;
        set
        {
            if (_isDone == value)
            {
                return;
            }

            _isDone = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(StateText));
            OnPropertyChanged(nameof(CheckGlyph));
        }
    }

    public string Category
    {
        get => _category;
        set
        {
            if (_category == value)
            {
                return;
            }

            _category = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CategoryLabel));
            OnPropertyChanged(nameof(CategoryBrush));
        }
    }

    public DateTime? CreatedAt
    {
        get => _createdAt;
        set
        {
            if (_createdAt == value)
            {
                return;
            }

            _createdAt = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayDate));
        }
    }

    [JsonIgnore]
    public string StateText => IsDone ? "已完成" : "待处理";

    [JsonIgnore]
    public string CheckGlyph => IsDone ? "●" : "○";

    [JsonIgnore]
    public string CategoryLabel => Category switch
    {
        "work" => "工作",
        _ => "生活",
    };

    [JsonIgnore]
    public Brush CategoryBrush => Category switch
    {
        "work" => CreateBrush("#FFBE63"),
        _ => CreateBrush("#68D79D"),
    };

    [JsonIgnore]
    public string DisplayDate => CreatedAt.HasValue ? CreatedAt.Value.ToString("MM/dd") : string.Empty;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private static SolidColorBrush CreateBrush(string hex)
    {
        return (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
    }
}

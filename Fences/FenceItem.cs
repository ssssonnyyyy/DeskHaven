using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;

namespace DeskHaven.Fences;

public sealed class FenceItem : INotifyPropertyChanged
{
    public FenceItem(string path, bool isDirectory, DateTime stamp, long length)
    {
        Path = path;
        IsDirectory = isDirectory;
        Stamp = stamp;
        Length = length;
        FileName = System.IO.Path.GetFileName(path);
        var ext = System.IO.Path.GetExtension(FileName);
        DisplayName = !isDirectory && (ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) ||
                                       ext.Equals(".url", StringComparison.OrdinalIgnoreCase))
            ? System.IO.Path.GetFileNameWithoutExtension(FileName)
            : FileName;
    }

    public string Path { get; }
    public bool IsDirectory { get; }
    public DateTime Stamp { get; }
    public long Length { get; }
    public string FileName { get; }
    public string DisplayName { get; }

    ImageSource? _icon;
    public ImageSource? Icon
    {
        get => _icon;
        set { _icon = value; OnChanged(); }
    }

    ImageSource? _cover;
    public ImageSource? Cover
    {
        get => _cover;
        set { _cover = value; OnChanged(); }
    }

    bool _isEditing;
    public bool IsEditing
    {
        get => _isEditing;
        set
        {
            if (_isEditing == value) return;
            _isEditing = value;
            OnChanged();
            OnChanged(nameof(NameVisibility));
            OnChanged(nameof(EditVisibility));
        }
    }

    public Visibility NameVisibility => IsEditing ? Visibility.Collapsed : Visibility.Visible;
    public Visibility EditVisibility => IsEditing ? Visibility.Visible : Visibility.Collapsed;

    public event PropertyChangedEventHandler? PropertyChanged;
    void OnChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

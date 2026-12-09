using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace LayerAlign.Core;

public readonly record struct ImagePoint(double X, double Y);

public sealed class ImageLayer : INotifyPropertyChanged
{
    private string filePath = "";
    private double opacity = 1;
    private ImagePoint? point1;
    private ImagePoint? point2;

    public string FilePath
    {
        get => filePath;
        set
        {
            if (filePath == value) return;
            filePath = value;
            Changed();
            Changed(nameof(Name));
        }
    }
    [JsonIgnore]
    public string Name => Path.GetFileName(FilePath);
    public double Opacity
    {
        get => opacity;
        set
        {
            if (!double.IsFinite(value) || value < 0 || value > 1)
                throw new ArgumentOutOfRangeException(nameof(value), "Непрозрачность должна быть от 0 до 1.");
            if (opacity == value) return;
            opacity = value;
            Changed();
        }
    }
    public ImagePoint? Point1
    {
        get => point1;
        set { if (point1 == value) return; point1 = value; Changed(); }
    }
    public ImagePoint? Point2
    {
        get => point2;
        set { if (point2 == value) return; point2 = value; Changed(); }
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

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
        set { filePath = value; Changed(); Changed(nameof(Name)); }
    }
    [JsonIgnore]
    public string Name => Path.GetFileName(FilePath);
    public double Opacity
    {
        get => opacity;
        set { opacity = Math.Clamp(value, 0, 1); Changed(); }
    }
    public ImagePoint? Point1
    {
        get => point1;
        set { point1 = value; Changed(); }
    }
    public ImagePoint? Point2
    {
        get => point2;
        set { point2 = value; Changed(); }
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

using System.ComponentModel;
using System.IO;
using System.Windows.Media.Imaging;
using LayerAlign.Core;

namespace LayerAlign.App;

internal sealed class ProjectSession
{
    public AlignmentProject Project { get; private set; } = new();
    public Dictionary<ImageLayer, BitmapSource> Images { get; } = [];
    public string? FilePath { get; private set; }
    public bool IsDirty { get; private set; }
    public event Action<bool>? Changed;

    public void Add(IEnumerable<string> paths)
    {
        var loaded = paths.Select(path => (Layer: new ImageLayer { FilePath = Path.GetFullPath(path) },
            Bitmap: ImageFiles.Load(path))).ToList();
        foreach (var item in loaded)
        {
            Images.Add(item.Layer, item.Bitmap);
            Project.Layers.Insert(0, item.Layer);
            item.Layer.PropertyChanged += LayerChanged;
        }
        if (loaded.Count > 0) MarkChanged(true);
    }

    public void Replace(ImageLayer layer, string path)
    {
        var bitmap = ImageFiles.Load(path);
        layer.PropertyChanged -= LayerChanged;
        Images[layer] = bitmap;
        layer.FilePath = Path.GetFullPath(path);
        layer.Point1 = null;
        layer.Point2 = null;
        layer.PropertyChanged += LayerChanged;
        MarkChanged(true);
    }

    public void Remove(ImageLayer layer)
    {
        layer.PropertyChanged -= LayerChanged;
        Project.Layers.Remove(layer);
        Images.Remove(layer);
        MarkChanged(true);
    }

    public void Move(int index, int next)
    {
        Project.Layers.Move(index, next);
        MarkChanged(true);
    }

    public void New() => Install(new AlignmentProject(), [], null);

    public void Load(string path)
    {
        var loaded = ProjectFile.Load(path);
        var bitmaps = loaded.Layers.ToDictionary(layer => layer, layer => ImageFiles.Load(layer.FilePath));
        foreach (var layer in loaded.Layers)
        {
            var bitmap = bitmaps[layer];
            foreach (var point in new[] { layer.Point1, layer.Point2 })
            {
                if (point is { } p && (!double.IsFinite(p.X) || !double.IsFinite(p.Y) ||
                    p.X < 0 || p.Y < 0 || p.X >= bitmap.PixelWidth || p.Y >= bitmap.PixelHeight))
                    throw new InvalidDataException($"Точка слоя «{layer.Name}» находится за границами изображения.");
            }
        }
        Install(loaded, bitmaps, Path.GetFullPath(path));
    }

    public void Save(string path)
    {
        EnsureOutputPath(path);
        ProjectFile.Save(Project, path);
        FilePath = Path.GetFullPath(path);
        IsDirty = false;
        Changed?.Invoke(false);
    }

    public void EnsureOutputPath(string path)
    {
        var fullPath = Path.GetFullPath(path);
        if (Images.Keys.Any(layer => string.Equals(layer.FilePath, fullPath, StringComparison.OrdinalIgnoreCase)))
            throw new IOException("Выберите имя, отличающееся от имени исходного изображения.");
    }

    public BitmapSource ExportPng(string path)
    {
        var fullPath = Path.GetFullPath(path);
        EnsureOutputPath(fullPath);
        if (string.Equals(FilePath, fullPath, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Выберите имя, отличающееся от имени файла проекта.");
        var result = new OverlayScene(Project, Images).RenderBitmap();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(result));
        var temporaryPath = Path.Combine(Path.GetDirectoryName(fullPath)!, $".{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = File.Create(temporaryPath)) encoder.Save(stream);
            File.Move(temporaryPath, fullPath, true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
        return result;
    }

    public string? AlignmentError()
    {
        if (Project.Layers.Count == 0) return "Добавьте изображения.";
        try
        {
            foreach (var layer in Project.Layers) AlignmentTransform.Validate(layer);
            return null;
        }
        catch (InvalidOperationException exception) { return exception.Message; }
    }

    private void Install(AlignmentProject project, Dictionary<ImageLayer, BitmapSource> bitmaps, string? path)
    {
        foreach (var layer in Project.Layers) layer.PropertyChanged -= LayerChanged;
        Project = project;
        Images.Clear();
        foreach (var pair in bitmaps) Images.Add(pair.Key, pair.Value);
        foreach (var layer in Project.Layers) layer.PropertyChanged += LayerChanged;
        FilePath = path;
        IsDirty = false;
        Changed?.Invoke(true);
    }

    private void LayerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ImageLayer.Name)) return;
        MarkChanged(e.PropertyName != nameof(ImageLayer.Opacity));
    }

    private void MarkChanged(bool geometryChanged)
    {
        IsDirty = true;
        Changed?.Invoke(geometryChanged);
    }
}

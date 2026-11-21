using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LayerAlign.Core;

namespace LayerAlign.App;

internal sealed class OverlayScene
{
    private readonly List<(ImageLayer Layer, BitmapSource Bitmap, Matrix Matrix)> items = [];
    public Rect Bounds { get; private set; } = Rect.Empty;

    public OverlayScene(AlignmentProject project, IReadOnlyDictionary<ImageLayer, BitmapSource> images)
    {
        if (project.Layers.Count == 0) throw new InvalidOperationException("Добавьте изображения.");
        var basis = project.Layers[^1];
        foreach (var layer in project.Layers.Reverse())
        {
            AlignmentTransform.Validate(layer);
            var transform = layer == basis ? AlignmentTransform.Identity : AlignmentTransform.Between(layer, basis);
            var matrix = new Matrix(transform.A, transform.B, -transform.B, transform.A, transform.X, transform.Y);
            var bitmap = images[layer];
            var bounds = new Rect(0, 0, bitmap.PixelWidth, bitmap.PixelHeight);
            bounds.Transform(matrix);
            Bounds = Rect.Union(Bounds, bounds);
            items.Add((layer, bitmap, matrix));
        }
    }

    public void Draw(DrawingContext dc, Point? hole = null, double radius = 0)
    {
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            var clip = index == items.Count - 1 && hole.HasValue && items.Count > 1;
            if (clip)
            {
                dc.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude,
                    new RectangleGeometry(Bounds), new EllipseGeometry(hole!.Value, radius, radius)));
            }
            dc.PushOpacity(item.Layer.Opacity);
            dc.PushTransform(new MatrixTransform(item.Matrix));
            dc.DrawImage(item.Bitmap, new Rect(0, 0, item.Bitmap.PixelWidth, item.Bitmap.PixelHeight));
            dc.Pop();
            dc.Pop();
            if (clip) dc.Pop();
        }
    }
}

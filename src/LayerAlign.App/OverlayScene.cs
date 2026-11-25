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

    public RenderTargetBitmap RenderBitmap()
    {
        var left = Math.Floor(Bounds.Left);
        var top = Math.Floor(Bounds.Top);
        var width = Math.Ceiling(Bounds.Right) - left;
        var height = Math.Ceiling(Bounds.Bottom) - top;
        if (!double.IsFinite(width * height) || width < 1 || height < 1 ||
            width > 32767 || height > 32767 || width * height > 50_000_000)
            throw new InvalidOperationException("Результат слишком большой для экспорта. Проверьте соответствие точек. Предел — 50 миллионов пикселей и 32767 по стороне.");
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new TranslateTransform(-left, -top));
            Draw(dc);
            dc.Pop();
        }
        var result = new RenderTargetBitmap((int)width, (int)height, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        result.Freeze();
        return result;
    }
}

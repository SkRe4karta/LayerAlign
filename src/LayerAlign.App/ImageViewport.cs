using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LayerAlign.Core;

namespace LayerAlign.App;

public sealed class ImageViewport : FrameworkElement
{
    private BitmapSource? image;
    private ImageLayer? layer;
    private double zoom = 1;
    private Vector offset;
    private Point? dragStart;
    private OverlayScene? scene;
    private Point? cursor;
    public bool ComparisonCircle { get; set; }
    internal bool IsOverlay => scene is not null;
    public int PointToSet { get; set; }
    public event Action<ImagePoint>? PointPicked;

    public ImageViewport()
    {
        ClipToBounds = true;
        Focusable = true;
        SizeChanged += (_, _) => Fit();
    }

    public void ShowImage(ImageLayer? selected, BitmapSource? bitmap, bool fit = true)
    {
        scene = null;
        layer = selected;
        image = bitmap;
        if (fit) Fit();
        InvalidateVisual();
    }

    public void Fit()
    {
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        var bounds = scene?.Bounds ?? (image is null ? Rect.Empty : new Rect(0, 0, image.PixelWidth, image.PixelHeight));
        if (bounds.IsEmpty) return;
        zoom = Math.Min(ActualWidth / bounds.Width, ActualHeight / bounds.Height) * 0.94;
        offset = new Vector((ActualWidth - bounds.Width * zoom) / 2 - bounds.X * zoom,
            (ActualHeight - bounds.Height * zoom) / 2 - bounds.Y * zoom);
        InvalidateVisual();
    }

    internal void ShowOverlay(OverlayScene overlay, bool fit = true)
    {
        scene = overlay;
        PointToSet = 0;
        if (fit) Fit();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Gainsboro, null, new Rect(RenderSize));
        if (scene is not null)
        {
            dc.PushTransform(new TranslateTransform(offset.X, offset.Y));
            dc.PushTransform(new ScaleTransform(zoom, zoom));
            Point? hole = ComparisonCircle && cursor is { } p
                ? new Point((p.X - offset.X) / zoom, (p.Y - offset.Y) / zoom) : null;
            scene.Draw(dc, hole, 60 / zoom);
            dc.Pop();
            dc.Pop();
            if (ComparisonCircle && cursor is { } center)
                dc.DrawEllipse(null, new Pen(Brushes.DimGray, 1), center, 60, 60);
            return;
        }
        if (image is null) return;
        dc.PushTransform(new TranslateTransform(offset.X, offset.Y));
        dc.PushTransform(new ScaleTransform(zoom, zoom));
        dc.PushOpacity(layer?.Opacity ?? 1);
        dc.DrawImage(image, new Rect(0, 0, image.PixelWidth, image.PixelHeight));
        dc.Pop();
        dc.Pop();
        dc.Pop();
        DrawPoint(dc, layer?.Point1, "1");
        DrawPoint(dc, layer?.Point2, "2");
    }

    private void DrawPoint(DrawingContext dc, ImagePoint? point, string label)
    {
        if (point is not { } p) return;
        var screen = new Point(p.X * zoom + offset.X, p.Y * zoom + offset.Y);
        dc.DrawEllipse(Brushes.White, new Pen(Brushes.Crimson, 2), screen, 7, 7);
        var text = new FormattedText(label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 15, Brushes.Crimson, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(text, screen + new Vector(10, -20));
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        var p = e.GetPosition(this);
        if (e.ChangedButton == MouseButton.Middle)
        {
            dragStart = p;
            CaptureMouse();
        }
        else if (e.ChangedButton == MouseButton.Left && PointToSet != 0 && image is not null)
        {
            var x = (p.X - offset.X) / zoom;
            var y = (p.Y - offset.Y) / zoom;
            if (x >= 0 && y >= 0 && x < image.PixelWidth && y < image.PixelHeight)
                PointPicked?.Invoke(new ImagePoint(x, y));
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        cursor = e.GetPosition(this);
        if (ComparisonCircle) InvalidateVisual();
        if (dragStart is not { } start) return;
        var next = e.GetPosition(this);
        offset += next - start;
        dragStart = next;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        cursor = null;
        InvalidateVisual();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.ChangedButton != MouseButton.Middle) return;
        dragStart = null;
        ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        dragStart = null;
        base.OnLostMouseCapture(e);
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        var p = e.GetPosition(this);
        var next = Math.Clamp(zoom * (e.Delta > 0 ? 1.2 : 1 / 1.2), 0.001, 100);
        offset = (Vector)p - ((Vector)p - offset) * (next / zoom);
        zoom = next;
        InvalidateVisual();
        e.Handled = true;
    }
}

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
        layer = selected;
        image = bitmap;
        if (fit) Fit();
        InvalidateVisual();
    }

    public void Fit()
    {
        if (image is null || ActualWidth <= 0 || ActualHeight <= 0) return;
        zoom = Math.Min(ActualWidth / image.PixelWidth, ActualHeight / image.PixelHeight) * 0.94;
        offset = new Vector((ActualWidth - image.PixelWidth * zoom) / 2, (ActualHeight - image.PixelHeight * zoom) / 2);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Gainsboro, null, new Rect(RenderSize));
        if (image is null) return;
        dc.PushTransform(new TranslateTransform(offset.X, offset.Y));
        dc.PushTransform(new ScaleTransform(zoom, zoom));
        dc.DrawImage(image, new Rect(0, 0, image.PixelWidth, image.PixelHeight));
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
        if (dragStart is not { } start) return;
        var next = e.GetPosition(this);
        offset += next - start;
        dragStart = next;
        InvalidateVisual();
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

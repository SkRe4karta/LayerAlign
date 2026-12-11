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
    private int draggedPoint;
    private OverlayScene? scene;
    private Point? cursor;
    private int pointToSet;
    private bool fitOnResize = true;

    public bool ComparisonCircle { get; set; }
    public double CircleRadius { get; set; } = 60;
    public double Zoom => zoom;
    internal bool IsOverlay => scene is not null;
    public int PointToSet
    {
        get => pointToSet;
        set
        {
            if (pointToSet == value) return;
            pointToSet = value;
            Cursor = value == 0 ? Cursors.Arrow : Cursors.Cross;
            InteractionChanged?.Invoke();
        }
    }

    public event Action<ImagePoint>? PointPicked;
    public event Action<int, ImagePoint>? PointMoved;
    public event Action<double>? ZoomChanged;
    public event Action? InteractionChanged;

    public ImageViewport()
    {
        ClipToBounds = true;
        Focusable = true;
        SizeChanged += (_, e) =>
        {
            if (fitOnResize) Fit();
            else
            {
                offset += new Vector((e.NewSize.Width - e.PreviousSize.Width) / 2,
                    (e.NewSize.Height - e.PreviousSize.Height) / 2);
                InvalidateVisual();
            }
        };
    }

    public void ShowImage(ImageLayer? selected, BitmapSource? bitmap, bool fit = true)
    {
        if (scene is not null || layer != selected) CancelInteraction();
        scene = null;
        layer = selected;
        image = bitmap;
        if (fit) Fit();
        InvalidateVisual();
    }

    private Rect ContentBounds => scene?.Bounds ??
        (image is null ? Rect.Empty : new Rect(0, 0, image.PixelWidth, image.PixelHeight));

    public void Fit()
    {
        fitOnResize = true;
        var bounds = ContentBounds;
        if (bounds.IsEmpty || ActualWidth <= 0 || ActualHeight <= 0) return;
        zoom = Math.Min(ActualWidth / bounds.Width, ActualHeight / bounds.Height) * 0.94;
        Center(bounds);
        ViewChanged();
    }

    public void ActualSize()
    {
        fitOnResize = false;
        zoom = 1;
        if (!ContentBounds.IsEmpty) Center(ContentBounds);
        ViewChanged();
    }

    private void Center(Rect bounds) => offset = new Vector(
        (ActualWidth - bounds.Width * zoom) / 2 - bounds.X * zoom,
        (ActualHeight - bounds.Height * zoom) / 2 - bounds.Y * zoom);

    private void ViewChanged()
    {
        ZoomChanged?.Invoke(zoom);
        InvalidateVisual();
    }

    internal void ShowOverlay(OverlayScene overlay, bool fit = true)
    {
        CancelInteraction();
        scene = overlay;
        if (fit) Fit();
        InvalidateVisual();
    }

    public void CancelInteraction()
    {
        PointToSet = 0;
        dragStart = null;
        draggedPoint = 0;
        if (IsMouseCaptured) ReleaseMouseCapture();
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(226, 231, 238)), null, new Rect(RenderSize));
        if (scene is not null)
        {
            var radius = CircleRadius / VisualTreeHelper.GetDpi(this).DpiScaleX;
            dc.PushTransform(new TranslateTransform(offset.X, offset.Y));
            dc.PushTransform(new ScaleTransform(zoom, zoom));
            Point? hole = ComparisonCircle && cursor is { } p ? ToImagePoint(p) : null;
            scene.Draw(dc, hole, radius / zoom);
            dc.Pop();
            dc.Pop();
            if (ComparisonCircle && cursor is { } center)
                dc.DrawEllipse(null, new Pen(Brushes.DimGray, 1), center, radius, radius);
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
        DrawPoint(dc, layer?.Point1, "1", Brushes.RoyalBlue);
        DrawPoint(dc, layer?.Point2, "2", Brushes.DarkOrange);
    }

    private Point ToImagePoint(Point screen) => new((screen.X - offset.X) / zoom, (screen.Y - offset.Y) / zoom);
    private Point ToScreenPoint(ImagePoint p) => new(p.X * zoom + offset.X, p.Y * zoom + offset.Y);

    private void DrawPoint(DrawingContext dc, ImagePoint? point, string label, Brush color)
    {
        if (point is not { } p) return;
        var screen = ToScreenPoint(p);
        dc.DrawEllipse(Brushes.White, new Pen(color, 2), screen, 8, 8);
        var text = new FormattedText(label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 15, color, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(text, screen + new Vector(11, -21));
    }

    private bool HitsPoint(Point screen, ImagePoint? point) =>
        point is { } p && (ToScreenPoint(p) - screen).Length <= 12;

    private void MovePoint(int number, Point screen)
    {
        if (image is null || scene is not null) return;
        var p = ToImagePoint(screen);
        PointMoved?.Invoke(number, new ImagePoint(
            Math.Clamp(p.X, 0, image.PixelWidth - 1),
            Math.Clamp(p.Y, 0, image.PixelHeight - 1)));
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        var p = e.GetPosition(this);
        if (e.ChangedButton == MouseButton.Middle)
        {
            fitOnResize = false;
            dragStart = p;
            CaptureMouse();
        }
        else if (e.ChangedButton == MouseButton.Left && scene is null && image is not null)
        {
            if (PointToSet != 0)
            {
                var point = ToImagePoint(p);
                if (point.X >= 0 && point.Y >= 0 && point.X < image.PixelWidth && point.Y < image.PixelHeight)
                    PointPicked?.Invoke(new ImagePoint(point.X, point.Y));
            }
            else
            {
                if (HitsPoint(p, layer?.Point1)) draggedPoint = 1;
                else if (HitsPoint(p, layer?.Point2)) draggedPoint = 2;
                if (draggedPoint != 0) CaptureMouse();
            }
        }
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        cursor = e.GetPosition(this);
        if (ComparisonCircle) InvalidateVisual();
        if (draggedPoint != 0)
        {
            MovePoint(draggedPoint, cursor.Value);
            return;
        }
        if (dragStart is not { } start) return;
        offset += cursor.Value - start;
        dragStart = cursor;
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
        if (e.ChangedButton == MouseButton.Middle) dragStart = null;
        if (e.ChangedButton == MouseButton.Left) draggedPoint = 0;
        if (dragStart is null && draggedPoint == 0 && IsMouseCaptured) ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        dragStart = null;
        draggedPoint = 0;
        base.OnLostMouseCapture(e);
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        ZoomAt(e.GetPosition(this), e.Delta > 0 ? 1.2 : 1 / 1.2);
        e.Handled = true;
    }

    internal void ZoomAt(Point p, double factor)
    {
        var next = Math.Clamp(zoom * factor, Math.Min(zoom, 1e-12), Math.Max(zoom, 1e6));
        offset = (Vector)p - ((Vector)p - offset) * (next / zoom);
        zoom = next;
        fitOnResize = false;
        ViewChanged();
    }
}

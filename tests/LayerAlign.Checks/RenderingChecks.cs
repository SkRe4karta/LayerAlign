using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LayerAlign.App;
using LayerAlign.Core;

namespace LayerAlign.Checks;

internal static class RenderingChecks
{
    public static void Run()
    {
        var session = new ProjectSession();
        session.Add([Check.FilePath("red.png"), Check.FilePath("blue.png")]);
        foreach (var layer in session.Project.Layers) Check.Mark(layer);
        var scene = new OverlayScene(session.Project, session.Images);
        var image = scene.RenderBitmap();
        Check.That(image.PixelWidth == 64 && image.PixelHeight == 48, "Неверные границы результата.");
        Check.That(Check.Pixel(image, 32, 24).B == 255, "Нарушен порядок слоёв.");
        session.Move(0, 1);
        var reordered = new OverlayScene(session.Project, session.Images).RenderBitmap();
        Check.That(Check.Pixel(reordered, 32, 24).R == 255, "Экспорт не учитывает перестановку слоёв.");
        session.Move(0, 1);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) scene.Draw(dc, new Point(32, 24), 8);
        var withCircle = new RenderTargetBitmap(64, 48, 96, 96, PixelFormats.Pbgra32);
        withCircle.Render(visual);
        Check.That(Check.Pixel(withCircle, 32, 24).R == 255, "Круг не открыл нижний слой.");
        Check.That(Check.Pixel(withCircle, 5, 5).B == 255, "Круг изменил область снаружи.");
        session.Project.Layers[0].Opacity = 0.5;
        var blended = Check.Pixel(scene.RenderBitmap(), 32, 24);
        Check.That(Math.Abs(blended.R - 127) <= 1 && Math.Abs(blended.B - 128) <= 1, "Неверная непрозрачность.");
        var path = Check.FilePath("export.png");
        session.ExportPng(path);
        Check.That(ImageFiles.Load(path).PixelWidth == 64, "Не открывается экспорт PNG.");
        var projectPath = Check.FilePath("export-project.json");
        session.Save(projectPath);
        Check.Throws<IOException>(() => session.ExportPng(projectPath));
        Check.Throws<IOException>(() => session.ExportPng(Check.FilePath("red.png")));
        var oldBytes = File.ReadAllBytes(path);
        var top = session.Project.Layers[0];
        top.Point1 = new ImagePoint(4, 4);
        top.Point2 = new ImagePoint(4.001, 4);
        Check.Throws<InvalidOperationException>(() => session.ExportPng(path));
        Check.That(oldBytes.SequenceEqual(File.ReadAllBytes(path)), "Ошибка экспорта повредила предыдущий файл.");

        var viewport = new ImageViewport();
        viewport.Measure(new Size(600, 400));
        viewport.Arrange(new Rect(0, 0, 600, 400));
        viewport.ShowOverlay(new OverlayScene(session.Project, session.Images));
        var fitted = viewport.Zoom;
        Check.That(fitted < 0.001, "Не подготовлен сценарий мелкого масштаба.");
        viewport.ZoomAt(new Point(300, 200), 1 / 1.2);
        Check.That(viewport.Zoom < fitted, "Колесо уменьшения увеличило масштаб.");
        viewport.ShowImage(new ImageLayer(), Check.Bitmap(1, 1, Colors.Red));
        fitted = viewport.Zoom;
        Check.That(fitted > 100, "Не подготовлен сценарий крупного масштаба.");
        viewport.ZoomAt(new Point(300, 200), 1.2);
        Check.That(viewport.Zoom > fitted, "Колесо увеличения уменьшило масштаб.");
        viewport.ActualSize();
        Check.That(viewport.Zoom == 1, "Масштаб 100% неверен.");
        viewport.PointToSet = 2;
        viewport.CancelInteraction();
        Check.That(viewport.PointToSet == 0, "Не отменена постановка точки.");
        DifferentSizes();
    }

    private static void DifferentSizes()
    {
        var basis = new ImageLayer { Point1 = new(4, 4), Point2 = new(40, 32) };
        var large = new ImageLayer { Point1 = new(16, 16), Point2 = new(160, 128) };
        var small = new ImageLayer { Point1 = new(2, 2), Point2 = new(20, 16) };
        var project = new AlignmentProject();
        project.Layers.Add(large);
        project.Layers.Add(small);
        project.Layers.Add(basis);
        var bitmaps = new Dictionary<ImageLayer, BitmapSource>
        {
            [basis] = Check.Bitmap(64, 48, Colors.Red),
            [large] = Check.Bitmap(256, 192, Colors.Blue, 300),
            [small] = Check.Bitmap(32, 24, Colors.Lime, 72)
        };
        var scene = new OverlayScene(project, bitmaps);
        Check.That(scene.Bounds == new Rect(0, 0, 64, 48), "Размеры или DPI повлияли на совмещение.");
        Check.That(AlignmentTransform.Between(large, basis).Scale == 0.25, "Большой слой не уменьшен.");
        Check.That(AlignmentTransform.Between(small, basis).Scale == 2, "Маленький слой не увеличен.");

        basis.Point1 = new(120, 20);
        basis.Point2 = new(120, 110);
        large.Point1 = new(10, 10);
        large.Point2 = new(40, 10);
        project.Layers.Remove(small);
        bitmaps[basis] = Check.Bitmap(300, 220, Colors.Red);
        bitmaps[large] = Check.Bitmap(60, 40, Colors.Blue);
        var rotated = new OverlayScene(project, bitmaps).RenderBitmap();
        Check.That(rotated.PixelWidth == 300 && rotated.PixelHeight == 230, "Обрезаны выступающие края.");
        Check.That(Check.Pixel(rotated, 120, 5).B == 255, "Потерян выступающий участок.");
        Check.That(Check.Pixel(rotated, 0, 0).A == 0, "Утрачена прозрачность пустого края.");
    }
}

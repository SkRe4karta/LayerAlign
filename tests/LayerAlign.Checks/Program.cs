using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LayerAlign.App;
using LayerAlign.Core;

namespace LayerAlign.Checks;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var testRoot = Path.Combine(Path.GetTempPath(), "LayerAlign.Checks");
        Check.DirectoryPath = Path.Combine(testRoot, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Check.DirectoryPath);
        try
        {
            Check.Write(Check.Bitmap(64, 48, Colors.Red), new PngBitmapEncoder(), Check.FilePath("red.png"));
            Check.Write(Check.Bitmap(64, 48, Colors.Blue), new PngBitmapEncoder(), Check.FilePath("blue.png"));
            Run("Масштаб, вращение и сдвиг", Transforms);
            Run("Загрузка изображений и TIFF", Formats);
            Run("Слои, JSON и ошибки операций", Sessions);
            Run("Повреждённые проекты и сохранность сеанса", InvalidProjects);
            Run("Наложение, круг, экспорт и зум", RenderingChecks.Run);
            Run("Параметры запуска, интерфейс и перетаскивание", InterfaceChecks.Run);
            if (args.Contains("--desktop")) Run("Диалоги и буфер обмена", InterfaceChecks.Desktop);
            var demoIndex = Array.IndexOf(args, "--demo");
            if (demoIndex >= 0)
            {
                if (demoIndex + 1 >= args.Length) throw new ArgumentException("После --demo нужен путь к JSON.");
                Run("Готовый проект и его экспорт", () => Demo(Path.GetFullPath(args[demoIndex + 1])));
            }
            var heicIndex = Array.IndexOf(args, "--heic");
            if (heicIndex >= 0)
            {
                if (heicIndex + 1 >= args.Length) throw new ArgumentException("После --heic нужен путь к файлу.");
                Run("HEIF/HEIC через кодек Windows", () =>
                    Check.That(ImageFiles.Load(Path.GetFullPath(args[heicIndex + 1])).PixelWidth > 0, "HEIC не декодирован."));
            }
            Console.WriteLine($"Успешно. Проверок {Check.Assertions}.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
        finally
        {
            // Удаляем только созданный этим запуском каталог с тестовыми файлами.
            if (string.Equals(Path.GetDirectoryName(Check.DirectoryPath), testRoot, StringComparison.OrdinalIgnoreCase))
                Directory.Delete(Check.DirectoryPath, true);
        }
    }

    private static void Run(string name, Action operation)
    {
        operation();
        Console.WriteLine($"PASS {name}");
    }

    private static void Demo(string path)
    {
        var session = new ProjectSession();
        session.Load(path);
        Check.That(session.AlignmentError() is null, "Демо требует разметки.");
        var basis = session.Project.Layers[^1];
        foreach (var layer in session.Project.Layers)
        {
            var transform = AlignmentTransform.Between(layer, basis);
            Check.Near(transform.Apply(layer.Point1!.Value), basis.Point1!.Value);
            Check.Near(transform.Apply(layer.Point2!.Value), basis.Point2!.Value);
            Console.WriteLine($"  {layer.Name} · ×{transform.Scale:0.####} · {transform.RotationDegrees:0.#}°");
        }
        var exported = session.ExportPng(Check.FilePath("demo-export.png"));
        Check.That(exported.PixelWidth > 0 && exported.PixelHeight > 0, "Демо не экспортировано.");
        Console.WriteLine($"  PNG · {exported.PixelWidth} × {exported.PixelHeight}");
    }

    private static void Transforms()
    {
        foreach (var scale in new[] { 0.001, 0.01, 0.25, 0.5, 1, 2, 4, 10, 100, 1000 })
        foreach (var angle in new[] { -179, -90, -17, 0, 45, 120, 179 })
        {
            var radians = angle * Math.PI / 180;
            var source = new ImageLayer { Point1 = new(10, 20), Point2 = new(240, 130) };
            ImagePoint Expected(ImagePoint p) => new(
                scale * (Math.Cos(radians) * p.X - Math.Sin(radians) * p.Y) - 1234,
                scale * (Math.Sin(radians) * p.X + Math.Cos(radians) * p.Y) + 4321);
            var target = new ImageLayer { Point1 = Expected(source.Point1.Value), Point2 = Expected(source.Point2.Value) };
            var result = AlignmentTransform.Between(source, target);
            Check.Near(result.Apply(source.Point1.Value), target.Point1.Value);
            Check.Near(result.Apply(source.Point2.Value), target.Point2.Value);
            Check.Near(result.Apply(new ImagePoint(75, 43)), Expected(new ImagePoint(75, 43)));
            Check.That(Math.Abs(result.Scale - scale) < 1e-8 * Math.Max(1, scale), "Неверный масштаб.");
            Check.That(Math.Abs(result.RotationDegrees - angle) < 1e-7, "Неверный поворот.");
        }
        var missing = new ImageLayer();
        Check.Throws<InvalidOperationException>(() => AlignmentTransform.Validate(missing));
        missing.Point1 = missing.Point2 = new ImagePoint(1, 1);
        Check.Throws<InvalidOperationException>(() => AlignmentTransform.Validate(missing));
        missing.Point2 = new ImagePoint(double.NaN, 0);
        Check.Throws<InvalidOperationException>(() => AlignmentTransform.Validate(missing));
        Check.Throws<ArgumentOutOfRangeException>(() => missing.Opacity = 1.1);
        Check.Throws<ArgumentOutOfRangeException>(() => missing.Opacity = double.NaN);
    }

    private static void Formats()
    {
        var image = Check.Bitmap(64, 48, Colors.Red, 300);
        foreach (var (extension, encoder) in new (string, BitmapEncoder)[]
        {
            ("png", new PngBitmapEncoder()), ("jpg", new JpegBitmapEncoder()),
            ("bmp", new BmpBitmapEncoder()), ("tiff", new TiffBitmapEncoder())
        })
        {
            var path = Check.FilePath("format." + extension);
            Check.Write(image, encoder, path);
            var loaded = ImageFiles.Load(path);
            Check.That(loaded.PixelWidth == 64 && loaded.PixelHeight == 48, "Изменились размеры исходника.");
            File.Move(path, path + ".moved");
            File.Move(path + ".moved", path);
        }
        var tiff = new TiffBitmapEncoder();
        tiff.Frames.Add(BitmapFrame.Create(image));
        tiff.Frames.Add(BitmapFrame.Create(Check.Bitmap(64, 48, Colors.Blue)));
        var multipage = Check.FilePath("multipage.tiff");
        using (var stream = File.Create(multipage)) tiff.Save(stream);
        Check.That(Check.Pixel(ImageFiles.Load(multipage), 10, 10).R == 255, "Загружена не первая страница TIFF.");
    }

    private static void Sessions()
    {
        var session = new ProjectSession();
        session.Add([Check.FilePath("red.png"), Check.FilePath("blue.png")]);
        var first = session.Project.Layers[0];
        var basis = session.Project.Layers[1];
        Check.That(session.IsDirty && first.Name == "blue.png", "Неверное добавление слоёв.");
        foreach (var layer in session.Project.Layers) Check.Mark(layer);
        first.Opacity = 0.4;
        var savedDirectory = Check.FilePath("saved");
        Directory.CreateDirectory(savedDirectory);
        var path = Path.Combine(savedDirectory, "project.json");
        session.Save(path);
        Check.That(!session.IsDirty, "Сохранённый проект помечен изменённым.");
        Check.That(!Path.IsPathRooted(JsonDocument.Parse(File.ReadAllText(path)).RootElement
            .GetProperty("Layers")[0].GetProperty("FilePath").GetString()), "Путь не относительный.");
        var restored = new ProjectSession();
        restored.Load(path);
        Check.That(restored.Project.Layers[0].Point2 == first.Point2 &&
            restored.Project.Layers[0].Opacity == 0.4, "JSON не восстановил свойства.");
        var original = restored.Project;
        File.WriteAllText(Check.FilePath("bad.json"), "{");
        Check.Throws<JsonException>(() => restored.Load(Check.FilePath("bad.json")));
        Check.That(ReferenceEquals(original, restored.Project), "Ошибка загрузки заменила сеанс.");
        File.WriteAllText(Check.FilePath("missing.json"), """{"Layers":[{"FilePath":"absent.png"}]}""");
        Check.Throws<FileNotFoundException>(() => restored.Load(Check.FilePath("missing.json")));
        Check.That(ReferenceEquals(original, restored.Project), "Отсутствующий исходник заменил сеанс.");
        File.WriteAllText(Check.FilePath("broken.png"), "invalid image");
        Check.Throws<IOException>(() => restored.Add([Check.FilePath("red.png"), Check.FilePath("broken.png")]));
        Check.That(restored.Project.Layers.Count == 2, "Набор добавлен частично.");
        Check.Throws<IOException>(() => restored.Replace(restored.Project.Layers[0], Check.FilePath("broken.png")));
        Check.That(restored.Project.Layers[0].Point1 == first.Point1, "Ошибка замены сбросила точки.");
        restored.Move(0, 1);
        Check.That(restored.Project.Layers[^1].Name == "blue.png", "Порядок не изменён.");
        restored.Replace(restored.Project.Layers[0], Check.FilePath("blue.png"));
        Check.That(restored.Project.Layers[0].Point1 is null && restored.Project.Layers[0].Point2 is null, "Замена оставила точки.");
        first.Point2 = first.Point1;
        session.Save(path);
        restored.Load(path);
        Check.That(restored.AlignmentError() is not null, "Совпадающие точки должны требовать исправления.");
        Check.That(restored.Project.Layers[0].Point2 == first.Point1, "Не восстановлена незавершённая разметка.");
        Check.Throws<IOException>(() => session.Save(first.FilePath));
        first.Opacity = 0.3;
        Check.Throws<DirectoryNotFoundException>(() => session.Save(Check.FilePath("absent/project.json")));
        Check.That(session.IsDirty, "Ошибка сохранения очистила изменения.");
        session.Remove(first);
        Check.That(session.Project.Layers.Count == 1, "Удаление не выполнено.");
        session.New();
        basis.Opacity = 0.2;
        Check.That(!session.IsDirty && session.Project.Layers.Count == 0, "Старые подписки меняют новый проект.");
    }

    private static void InvalidProjects()
    {
        var session = new ProjectSession();
        session.Add([Check.FilePath("red.png")]);
        Check.Mark(session.Project.Layers[0]);
        var saved = Check.FilePath("valid.json");
        session.Save(saved);
        var original = session.Project;
        var bitmap = session.Images[original.Layers[0]];
        foreach (var json in new[]
        {
            "null", "[]", "{\"Layers\":null}", "{\"Layers\":[null]}",
            "{\"Layers\":[{}]}", "{\"Layers\":[],\"Unknown\":1}",
            """{"Layers":[{"FilePath":"red.png","Opacity":-1}]}""",
            """{"Layers":[{"FilePath":"red.png","Opacity":2}]}""",
            """{"Layers":[{"FilePath":"red.png","Point1":{"X":64,"Y":0}}]}""",
            """{"Layers":[{"FilePath":"red.png","Point2":{"X":0,"Y":-1}}]}"""
        })
        {
            var path = Check.FilePath("invalid.json");
            File.WriteAllText(path, json);
            Check.Throws<Exception>(() => session.Load(path));
            Check.That(ReferenceEquals(session.Project, original) &&
                ReferenceEquals(session.Images[original.Layers[0]], bitmap) &&
                session.FilePath == saved && !session.IsDirty,
                "Ошибка JSON изменила текущий проект, изображения или путь сохранения.");
        }
        var oldBytes = File.ReadAllBytes(saved);
        session.Project.Layers[0].Opacity = 0.7;
        var denied = false;
        using (var locked = new FileStream(saved, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            try { session.Save(saved); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { denied = true; }
        }
        Check.That(denied, "Сохранение не отклонено при блокировке файла.");
        Check.That(session.IsDirty && oldBytes.SequenceEqual(File.ReadAllBytes(saved)),
            "Неудачное сохранение повредило файл или сбросило изменения.");
        Check.That(!Directory.EnumerateFiles(Check.DirectoryPath, "*.tmp").Any(),
            "После ошибки остался временный файл.");
    }
}

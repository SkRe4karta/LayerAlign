using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using LayerAlign.Core;
using Microsoft.Win32;

namespace LayerAlign.App;

public partial class MainWindow : Window
{
    private AlignmentProject project = new();
    private readonly Dictionary<ImageLayer, BitmapSource> images = [];
    private string? projectPath;
    private ImageLayer? Selected => LayerList?.SelectedItem as ImageLayer;

    public MainWindow()
    {
        InitializeComponent();
        LayerList.ItemsSource = project.Layers;
        Viewport.PointPicked += PickPoint;
        PreviewKeyDown += HandleKeys;
    }

    private void Run(Action operation)
    {
        try { operation(); }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            MessageBox.Show(this, exception.Message, "Наложение изображений", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void AddImages(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = ImageFiles.Filter, Multiselect = true };
        if (dialog.ShowDialog(this) != true) return;
        Run(() => AddPaths(dialog.FileNames));
    }

    private void AddPaths(IEnumerable<string> paths)
    {
        // Читаем весь набор до изменения текущего проекта.
        var loaded = paths.Select(path => (Layer: new ImageLayer { FilePath = Path.GetFullPath(path) },
            Bitmap: ImageFiles.Load(path))).ToList();
        foreach (var item in loaded)
        {
            images.Add(item.Layer, item.Bitmap);
            project.Layers.Insert(0, item.Layer);
        }
        if (loaded.Count > 0) LayerList.SelectedItem = loaded[^1].Layer;
    }

    private void ReplaceImage(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } layer) return;
        var dialog = new OpenFileDialog { Filter = ImageFiles.Filter };
        if (dialog.ShowDialog(this) != true) return;
        Run(() =>
        {
            var bitmap = ImageFiles.Load(dialog.FileName);
            images[layer] = bitmap;
            layer.FilePath = dialog.FileName;
            layer.Point1 = null;
            layer.Point2 = null;
            ShowSelected();
        });
    }

    private void DeleteLayer(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } layer) return;
        var index = LayerList.SelectedIndex;
        images.Remove(layer);
        project.Layers.Remove(layer);
        LayerList.SelectedIndex = Math.Min(index, project.Layers.Count - 1);
        ShowSelected();
    }

    private void MoveUp(object sender, RoutedEventArgs e) => MoveLayer(-1);
    private void MoveDown(object sender, RoutedEventArgs e) => MoveLayer(1);

    private void MoveLayer(int delta)
    {
        var overlay = Viewport.IsOverlay;
        var index = LayerList.SelectedIndex;
        var next = index + delta;
        if (index < 0 || next < 0 || next >= project.Layers.Count) return;
        project.Layers.Move(index, next);
        LayerList.SelectedIndex = next;
        if (overlay) Run(() => ShowOverlay());
        else ShowSelected();
    }

    private void SelectLayer(object sender, SelectionChangedEventArgs e) => ShowSelected();

    private void ShowSelected(bool fit = true)
    {
        Viewport.PointToSet = 0;
        var layer = Selected;
        OpacitySlider.Value = layer?.Opacity ?? 1;
        Viewport.ShowImage(layer, layer is null ? null : images[layer], fit);
        UpdatePointInfo();
        Status.Text = layer is null ? "Добавьте изображения." : $"Исходник · {layer.Name}. Колесо — масштаб, средняя кнопка — перемещение.";
    }

    private void SetPoint1(object sender, RoutedEventArgs e) => StartPoint(1);
    private void SetPoint2(object sender, RoutedEventArgs e) => StartPoint(2);

    private void StartPoint(int number)
    {
        if (Selected is null) return;
        ShowSelected(Viewport.IsOverlay);
        Viewport.PointToSet = number;
        Status.Text = $"Щёлкните по изображению, чтобы установить точку {number}.";
    }

    private void PickPoint(ImagePoint point)
    {
        if (Selected is not { } layer) return;
        if (Viewport.PointToSet == 1) layer.Point1 = point;
        else layer.Point2 = point;
        ShowSelected(false);
    }

    private void UpdatePointInfo()
    {
        static string Format(ImagePoint? p) => p is { } point ? $"{point.X:F1}, {point.Y:F1}" : "не задана";
        PointInfo.Text = Selected is { } layer ? $"Точка 1 · {Format(layer.Point1)}\nТочка 2 · {Format(layer.Point2)}" : "";
    }

    private void FitView(object sender, RoutedEventArgs e) => Viewport.Fit();

    private void AlignImages(object sender, RoutedEventArgs e) => Run(() => ShowOverlay());

    private void ShowOverlay(bool fit = true)
    {
        Viewport.ShowOverlay(new OverlayScene(project, images), fit);
        Status.Text = "Наложение. Нижний слой — основа. Колесо — масштаб, средняя кнопка — перемещение.";
    }

    private void ChangeOpacity(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (Selected is not { } layer) return;
        layer.Opacity = e.NewValue;
        Viewport.InvalidateVisual();
    }

    private void ToggleCircle(object sender, RoutedEventArgs e)
    {
        Viewport.ComparisonCircle = CircleToggle.IsChecked == true;
        Viewport.InvalidateVisual();
    }

    private void OpenProject(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Проект наложения|*.json" };
        if (dialog.ShowDialog(this) == true) Run(() => LoadProject(dialog.FileName));
    }

    private void SaveProject(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Filter = "Проект наложения|*.json",
            FileName = projectPath ?? "project.json", DefaultExt = ".json" };
        if (dialog.ShowDialog(this) != true) return;
        Run(() =>
        {
            if (images.Keys.Any(layer => string.Equals(layer.FilePath, dialog.FileName, StringComparison.OrdinalIgnoreCase)))
                throw new IOException("Выберите имя, отличающееся от имени исходного изображения.");
            ProjectFile.Save(project, dialog.FileName);
            projectPath = dialog.FileName;
            Status.Text = "Проект сохранён.";
        });
    }

    private void LoadProject(string path)
    {
        var loaded = ProjectFile.Load(path);
        var loadedImages = loaded.Layers.ToDictionary(layer => layer, layer => ImageFiles.Load(layer.FilePath));
        foreach (var layer in loaded.Layers)
        {
            var bitmap = loadedImages[layer];
            foreach (var point in new[] { layer.Point1, layer.Point2 })
            {
                if (point is { } p && (!double.IsFinite(p.X) || !double.IsFinite(p.Y) ||
                    p.X < 0 || p.Y < 0 || p.X >= bitmap.PixelWidth || p.Y >= bitmap.PixelHeight))
                    throw new InvalidDataException($"Точка слоя «{layer.Name}» находится за границами изображения.");
            }
        }
        var complete = loaded.Layers.Count > 0 && loaded.Layers.All(layer => layer.Point1.HasValue && layer.Point2.HasValue);
        var overlay = complete ? new OverlayScene(loaded, loadedImages) : null;
        // Текущий сеанс меняется только после полной проверки нового.
        LayerList.ItemsSource = null;
        project = loaded;
        images.Clear();
        foreach (var item in loadedImages) images.Add(item.Key, item.Value);
        LayerList.ItemsSource = project.Layers;
        LayerList.SelectedIndex = project.Layers.Count > 0 ? 0 : -1;
        projectPath = Path.GetFullPath(path);
        ShowSelected();
        if (overlay is not null)
        {
            Viewport.ShowOverlay(overlay);
            Status.Text = "Проект загружен. Показано наложение.";
        }
    }

    internal void OpenArguments(string[] args)
    {
        if (args.Length == 0) return;
        if (args.Length == 1 && args[0] is "--help" or "-h" or "/?")
        {
            ShowHelp(this, new RoutedEventArgs());
            return;
        }
        Run(() =>
        {
            if (args.Length == 1 && Path.GetExtension(args[0]).Equals(".json", StringComparison.OrdinalIgnoreCase))
                LoadProject(args[0]);
            else
            {
                if (args.Any(path => Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException("Передайте один JSON или список изображений.");
                AddPaths(args);
            }
        });
    }

    private void HandleKeys(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F1)
        {
            ShowHelp(this, new RoutedEventArgs());
            e.Handled = true;
            return;
        }
        if (Keyboard.Modifiers != ModifierKeys.Control) return;
        if (e.Key == Key.O) { OpenProject(this, new RoutedEventArgs()); e.Handled = true; }
        if (e.Key == Key.S) { SaveProject(this, new RoutedEventArgs()); e.Handled = true; }
    }

    private void ExportPng(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Filter = "PNG|*.png", FileName = "overlay.png", DefaultExt = ".png" };
        if (dialog.ShowDialog(this) != true) return;
        Run(() =>
        {
            if (images.Keys.Any(layer => string.Equals(layer.FilePath, dialog.FileName, StringComparison.OrdinalIgnoreCase)))
                throw new IOException("Выберите имя, отличающееся от имени исходного изображения.");
            var result = new OverlayScene(project, images).RenderBitmap();
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(result));
            var temporaryPath = Path.Combine(Path.GetDirectoryName(dialog.FileName)!, $".{Guid.NewGuid():N}.tmp");
            try
            {
                using (var stream = File.Create(temporaryPath)) encoder.Save(stream);
                File.Move(temporaryPath, dialog.FileName, true);
            }
            finally
            {
                if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
            }
            Status.Text = $"PNG сохранён · {result.PixelWidth} × {result.PixelHeight}.";
        });
    }

    private void CopyResult(object sender, RoutedEventArgs e) => Run(() =>
    {
        Clipboard.SetImage(new OverlayScene(project, images).RenderBitmap());
        Status.Text = "Результат скопирован в буфер обмена.";
    });

    private void ShowHelp(object sender, RoutedEventArgs e) => MessageBox.Show(this,
        """
        1. Добавьте изображения. Верхние слои рисуются поверх нижнего.
        2. Выберите слой. Нажмите «Точка 1» и щёлкните по первой детали.
        3. Поставьте «Точку 2» на другой детали. Повторите на каждом слое
           в том же порядке. Разнесите точки подальше для точного совмещения.
        4. Нажмите «Наложить». Нижний слой служит основой.

        Колесо мыши — масштаб вокруг курсора.
        Средняя кнопка мыши — перемещение.
        «Вписать в окно» — показать изображение целиком.
        Непрозрачность — видимость выбранного слоя от 0 до 100%.
        Круг сравнения — временное отверстие в верхнем слое под курсором.
        Выбор слоя возвращает его исходник. «Наложить» показывает результат.
        Замена изображения очищает его точки.

        Ctrl+O — открыть JSON. Ctrl+S — сохранить JSON. F1 — справка.
        JSON хранит пути к исходным изображениям, точки, порядок и прозрачность.
        Сохраняйте исходники рядом с проектом при переносе на другой компьютер.
        Экспорт PNG и копирование включают все слои, без меток и круга.

        Запуск из PowerShell
        .\LayerAlign.App.exe "old.png" "new.png"
        .\LayerAlign.App.exe "project.json"
        .\LayerAlign.App.exe --help

        PNG, JPEG, TIFF (первая страница), BMP и HEIF/HEIC.
        Для HEIF/HEIC нужны совместимые кодеки HEIF/HEVC в Windows.
        """, "Управление и параметры запуска", MessageBoxButton.OK, MessageBoxImage.Information);
}

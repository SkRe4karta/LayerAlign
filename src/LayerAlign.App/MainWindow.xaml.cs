using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using LayerAlign.Core;
using Microsoft.Win32;

namespace LayerAlign.App;

public partial class MainWindow : Window
{
    private AlignmentProject project = new();
    private readonly Dictionary<ImageLayer, BitmapSource> images = [];
    private ImageLayer? Selected => LayerList?.SelectedItem as ImageLayer;

    public MainWindow()
    {
        InitializeComponent();
        LayerList.ItemsSource = project.Layers;
        Viewport.PointPicked += PickPoint;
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
        ShowSelected(false);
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
}

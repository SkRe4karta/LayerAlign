using System.ComponentModel;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using LayerAlign.Core;
using Microsoft.Win32;

namespace LayerAlign.App;

public partial class MainWindow : Window
{
    private readonly ProjectSession session = new();
    private readonly ObservableCollection<LayerEntry> layerEntries = [];
    private ImageLayer? Selected => (LayerList?.SelectedItem as LayerEntry)?.Layer;
    private bool ready;
    private bool updating;

    public MainWindow()
    {
        InitializeComponent();
        ready = true;
        LayerList.ItemsSource = layerEntries;
        session.Changed += SessionChanged;
        Viewport.PointPicked += PickPoint;
        Viewport.PointMoved += MovePoint;
        Viewport.InteractionChanged += UpdateControls;
        Viewport.ZoomChanged += value => ZoomText.Text = $"{value * 100:0.##}%";
        PreviewKeyDown += HandleKeys;
        Closing += ConfirmClose;
        UpdateControls();
    }

    private bool Run(Action operation)
    {
        try { operation(); return true; }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            AppDialog.ShowMessage(this, "Не удалось выполнить действие", exception.Message);
            return false;
        }
    }

    private void SessionChanged(bool geometryChanged)
    {
        if (geometryChanged)
        {
            RefreshLayerEntries();
            SetEditMode(false);
            UpdateSelection(false);
        }
        else Viewport.InvalidateVisual();
        UpdateControls();
    }

    private void RefreshLayerEntries()
    {
        var layers = session.Project.Layers;
        if (layerEntries.Count == layers.Count && layerEntries.Select(entry => entry.Layer).SequenceEqual(layers) &&
            layerEntries.All(entry => ReferenceEquals(entry.Thumbnail, session.Images[entry.Layer]))) return;
        var selected = Selected;
        updating = true;
        layerEntries.Clear();
        for (var index = 0; index < layers.Count; index++)
            layerEntries.Add(new LayerEntry(layers[index], session.Images[layers[index]],
                index == layers.Count - 1 ? "Основа" : ""));
        LayerList.SelectedItem = layerEntries.FirstOrDefault(entry => entry.Layer == selected) ?? layerEntries.FirstOrDefault();
        updating = false;
    }

    private void AddImages(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = ImageFiles.Filter, Multiselect = true };
        if (dialog.ShowDialog(this) != true) return;
        Run(() => AddPaths(dialog.FileNames));
    }

    private void AddPaths(IEnumerable<string> paths)
    {
        session.Add(paths);
        if (session.Project.Layers.Count > 0) LayerList.SelectedIndex = 0;
        UpdateSelection(true);
    }

    private static string[] DroppedImages(IDataObject data)
    {
        if (!data.GetDataPresent(DataFormats.FileDrop) || data.GetData(DataFormats.FileDrop) is not string[] paths)
            return [];
        return paths.Length > 0 && paths.All(path => ImageFiles.IsSupported(path) && File.Exists(path)) ? paths : [];
    }

    private void PreviewFileDrag(object sender, DragEventArgs e)
    {
        var accepted = (e.AllowedEffects & DragDropEffects.Copy) != 0 && DroppedImages(e.Data).Length > 0;
        e.Effects = accepted ? DragDropEffects.Copy : DragDropEffects.None;
        DropHint.Visibility = accepted ? Visibility.Visible : Visibility.Collapsed;
        e.Handled = true;
    }

    private void LeaveFileDrag(object sender, DragEventArgs e) => DropHint.Visibility = Visibility.Collapsed;

    private void DropFiles(object sender, DragEventArgs e)
    {
        DropHint.Visibility = Visibility.Collapsed;
        e.Handled = true;
        e.Effects = DragDropEffects.None;
        var paths = DroppedImages(e.Data);
        if ((e.AllowedEffects & DragDropEffects.Copy) == 0 || paths.Length == 0) return;
        if (Run(() => AddPaths(paths)))
        {
            e.Effects = DragDropEffects.Copy;
            Status.Text = $"Добавлено изображений · {paths.Length}. Отметьте точки на новых слоях.";
        }
    }

    private void ReplaceImage(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } layer) return;
        var dialog = new OpenFileDialog { Filter = ImageFiles.Filter };
        if (dialog.ShowDialog(this) == true)
            Run(() => { session.Replace(layer, dialog.FileName); UpdateSelection(true); });
    }

    private void DeleteLayer(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } layer) return;
        var index = LayerList.SelectedIndex;
        session.Remove(layer);
        LayerList.SelectedIndex = Math.Min(index, session.Project.Layers.Count - 1);
        UpdateSelection(true);
    }

    private void MoveUp(object sender, RoutedEventArgs e) => MoveLayer(-1);
    private void MoveDown(object sender, RoutedEventArgs e) => MoveLayer(1);

    private void MoveLayer(int delta)
    {
        var index = LayerList.SelectedIndex;
        var next = index + delta;
        if (index < 0 || next < 0 || next >= session.Project.Layers.Count) return;
        session.Move(index, next);
        LayerList.SelectedIndex = next;
    }

    private void SelectLayer(object sender, SelectionChangedEventArgs e)
    {
        if (!ready || updating) return;
        if (!Viewport.IsOverlay) Viewport.PointToSet = 0;
        UpdateSelection(true);
    }

    private void UpdateSelection(bool fit)
    {
        updating = true;
        OpacitySlider.Value = Selected?.Opacity ?? 1;
        updating = false;
        if (!Viewport.IsOverlay)
            Viewport.ShowImage(Selected, Selected is null ? null : session.Images[Selected], fit);
        UpdateControls();
    }

    private void SetEditMode(bool fit)
    {
        updating = true;
        ModeSelector.SelectedIndex = 0;
        updating = false;
        Viewport.PointToSet = 0;
        Viewport.ShowImage(Selected, Selected is null ? null : session.Images.GetValueOrDefault(Selected), fit);
        Status.Text = "Разметка. Укажите две одинаковые детали на каждом изображении.";
    }

    private void ChangeMode(object sender, SelectionChangedEventArgs e)
    {
        if (!ready || updating) return;
        if (ModeSelector.SelectedIndex == 1) AlignImages(sender, e);
        else SetEditMode(true);
        UpdateControls();
    }

    private void SetPoint1(object sender, RoutedEventArgs e) => StartPoint(1);
    private void SetPoint2(object sender, RoutedEventArgs e) => StartPoint(2);

    private void StartPoint(int number)
    {
        if (Selected is null) return;
        SetEditMode(Viewport.IsOverlay);
        Viewport.PointToSet = number;
        Status.Text = $"Щёлкните по изображению, чтобы установить точку {number}. Esc — отмена.";
        UpdateControls();
    }

    private void PickPoint(ImagePoint point)
    {
        if (Selected is not { } layer) return;
        var number = Viewport.PointToSet;
        if (number == 1) layer.Point1 = point;
        if (number == 2) layer.Point2 = point;
        Viewport.PointToSet = 0;
        UpdateControls();
    }

    private void MovePoint(int number, ImagePoint point)
    {
        if (Selected is not { } layer) return;
        if (number == 1) layer.Point1 = point;
        else layer.Point2 = point;
    }

    private void UpdateControls()
    {
        if (!ready) return;
        Title = $"{(session.IsDirty ? "* " : "")}{Path.GetFileName(session.FilePath) ?? "Новый проект"} — Наложение изображений";
        var selected = Selected is not null;
        ReplaceButton.IsEnabled = selected;
        DeleteButton.IsEnabled = selected;
        UpButton.IsEnabled = selected && LayerList.SelectedIndex > 0;
        DownButton.IsEnabled = selected && LayerList.SelectedIndex < session.Project.Layers.Count - 1;
        Point1Button.IsEnabled = selected;
        Point2Button.IsEnabled = selected;
        Point1Button.FontWeight = Viewport.PointToSet == 1 ? FontWeights.Bold : FontWeights.Normal;
        Point2Button.FontWeight = Viewport.PointToSet == 2 ? FontWeights.Bold : FontWeights.Normal;
        Point1Button.Background = (Brush)FindResource(Viewport.PointToSet == 1 ? "AccentSoftBrush" : "PanelBrush");
        Point2Button.Background = (Brush)FindResource(Viewport.PointToSet == 2 ? "AccentSoftBrush" : "PanelBrush");
        OpacitySlider.IsEnabled = selected;
        var error = session.AlignmentError();
        AlignButton.IsEnabled = error is null;
        AlignButton.ToolTip = error ?? "Совместить слои по двум точкам";
        ExportMenu.IsEnabled = error is null;
        CopyMenu.IsEnabled = error is null;
        CircleToggle.IsEnabled = Viewport.IsOverlay && session.Project.Layers.Count > 1;
        OverlayModeItem.IsEnabled = error is null;
        ActualSizeButton.IsEnabled = FitButton.IsEnabled = selected || Viewport.IsOverlay;
        EmptyState.Visibility = session.Project.Layers.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Readiness.Visibility = session.Project.Layers.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        Readiness.Text = Viewport.PointToSet != 0 ? $"Щёлкните для точки {Viewport.PointToSet}. Esc — отмена." :
            Viewport.IsOverlay ? "Колесо — масштаб · средняя кнопка — перемещение" :
            error ?? "Точки готовы. Можно выполнить наложение.";
        static string Format(ImagePoint? p) => p is { } point ? $"{point.X:F1}, {point.Y:F1}" : "не задана";
        PointInfo.Text = Selected is { } layer ? $"Точка 1 · {Format(layer.Point1)}\nТочка 2 · {Format(layer.Point2)}" : "";
    }

    private void FitView(object sender, RoutedEventArgs e) => Viewport.Fit();
    private void ResizeSidebar(object sender, SizeChangedEventArgs e) =>
        LayerSettings.MaxHeight = Math.Clamp(e.NewSize.Height - 210, 170, 298);
    private void ActualSize(object sender, RoutedEventArgs e) => Viewport.ActualSize();
    private void ChangeRadius(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!ready) return;
        Viewport.CircleRadius = e.NewValue;
        Viewport.InvalidateVisual();
    }

    private void AlignImages(object sender, RoutedEventArgs e)
    {
        if (!Run(() =>
        {
            Viewport.ShowOverlay(new OverlayScene(session.Project, session.Images));
            updating = true;
            ModeSelector.SelectedIndex = 1;
            updating = false;
            Status.Text = "Наложение. Выберите слой для изменения непрозрачности.";
        })) SetEditMode(false);
        UpdateControls();
    }

    private void ChangeOpacity(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!ready || updating || Selected is not { } layer) return;
        layer.Opacity = e.NewValue;
    }

    private void ToggleCircle(object sender, RoutedEventArgs e)
    {
        if (!ready) return;
        Viewport.ComparisonCircle = CircleToggle.IsChecked == true;
        Viewport.InvalidateVisual();
    }

    private bool ConfirmDiscard()
    {
        if (!session.IsDirty) return true;
        var answer = AppDialog.Confirm(this);
        return answer == SaveDecision.Discard || (answer == SaveDecision.Save && Save(false));
    }

    private void ConfirmClose(object? sender, CancelEventArgs e) => e.Cancel = !ConfirmDiscard();

    private void NewProject(object sender, RoutedEventArgs e)
    {
        if (!ConfirmDiscard()) return;
        session.New();
        SetEditMode(true);
    }

    private void OpenProject(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Проект наложения|*.json" };
        if (dialog.ShowDialog(this) != true || !ConfirmDiscard()) return;
        Run(() => LoadProject(dialog.FileName));
    }

    private void LoadProject(string path)
    {
        session.Load(path);
        LayerList.SelectedIndex = session.Project.Layers.Count > 0 ? 0 : -1;
        UpdateSelection(true);
        if (session.AlignmentError() is null) AlignImages(this, new RoutedEventArgs());
    }

    private void SaveProject(object sender, RoutedEventArgs e) => Save(false);
    private void SaveProjectAs(object sender, RoutedEventArgs e) => Save(true);

    private bool Save(bool saveAs)
    {
        var path = session.FilePath;
        if (saveAs || path is null)
        {
            var dialog = new SaveFileDialog { Filter = "Проект наложения|*.json",
                FileName = path ?? "project.json", DefaultExt = ".json" };
            if (dialog.ShowDialog(this) != true) return false;
            path = dialog.FileName;
        }
        return Run(() => { session.Save(path); Status.Text = "Проект сохранён."; });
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
        if (e.Key == Key.Escape && (Viewport.PointToSet != 0 || Viewport.IsMouseCaptured))
        {
            Viewport.CancelInteraction();
            Status.Text = "Постановка точки отменена.";
            e.Handled = true;
            return;
        }
        if (e.Key == Key.F1) { ShowHelp(this, new RoutedEventArgs()); e.Handled = true; return; }
        if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.S)
        {
            Save(true);
            e.Handled = true;
            return;
        }
        if (Keyboard.Modifiers != ModifierKeys.Control) return;
        if (e.Key == Key.O) { OpenProject(this, new RoutedEventArgs()); e.Handled = true; }
        if (e.Key == Key.S) { Save(false); e.Handled = true; }
        if (e.Key == Key.N) { NewProject(this, new RoutedEventArgs()); e.Handled = true; }
    }

    private void ExportPng(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Filter = "PNG|*.png", FileName = "overlay.png", DefaultExt = ".png" };
        if (dialog.ShowDialog(this) != true) return;
        Run(() =>
        {
            session.EnsureOutputPath(dialog.FileName);
            if (string.Equals(session.FilePath, dialog.FileName, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Выберите имя, отличающееся от имени файла проекта.");
            var result = new OverlayScene(session.Project, session.Images).RenderBitmap();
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
        Clipboard.SetImage(new OverlayScene(session.Project, session.Images).RenderBitmap());
        Status.Text = "Результат скопирован в буфер обмена.";
    });

    private void ShowHelp(object sender, RoutedEventArgs e) => AppDialog.ShowMessage(this, "Управление и параметры запуска",
        """
        Добавьте изображения кнопкой или перетащите их из Проводника в окно.
        Поставьте по две соответствующие точки на каждом слое.
        «Разметка» показывает исходник, «Наложение» совмещает все слои.
        В режиме наложения выбор слоя сохраняет общий вид.
        Нижний слой служит основой. Изменение разметки сбрасывает наложение.
        Непрозрачность действует в обоих режимах.

        Колесо — масштаб. Средняя кнопка — перемещение.
        Перетаскивайте маркеры точек левой кнопкой в режиме разметки.
        Esc отменяет постановку точки. «100%» задаёт масштаб 1:1.
        «Вписать в окно» показывает результат целиком.
        Круг сравнения открывает слой под верхним изображением.
        Радиус круга регулируется в экранных пикселях.
        Замена изображения очищает его точки.

        Ctrl+N — новый проект. Ctrl+O — открыть.
        Ctrl+S — сохранить. Ctrl+Shift+S — сохранить как. F1 — справка.
        JSON хранит пути к исходникам, порядок, точки и непрозрачность.
        Для переноса копируйте JSON вместе с исходниками.
        Экспорт PNG и копирование включают все слои без меток и круга.

        Запуск из PowerShell
        .\LayerAlign.App.exe "old.png" "new.png"
        .\LayerAlign.App.exe "project.json"
        .\LayerAlign.App.exe --help

        PNG, JPEG, TIFF (первая страница), BMP и HEIF/HEIC.
        Для HEIF/HEIC нужны совместимые кодеки HEIF/HEVC в Windows.
        """);
}

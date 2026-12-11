using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using LayerAlign.App;

namespace LayerAlign.Checks;

internal static class InterfaceChecks
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public static void Run()
    {
        var window = new MainWindow();
        var session = (ProjectSession)typeof(MainWindow).GetField("session", Flags)!.GetValue(window)!;
        window.OpenArguments([Check.FilePath("red.png"), Check.FilePath("blue.png")]);
        Check.That(window.LayerList.Items.Count == 2 && session.IsDirty, "Не загружены аргументы изображений.");
        foreach (var layer in session.Project.Layers) Check.Mark(layer);
        window.ModeSelector.SelectedIndex = 1;
        Check.That(window.Viewport.IsOverlay, "Режим наложения не включён.");
        window.Viewport.Measure(new Size(600, 400));
        window.Viewport.Arrange(new Rect(0, 0, 600, 400));
        window.Viewport.Fit();
        var zoom = window.Viewport.Zoom;
        window.LayerList.SelectedIndex = 1;
        Check.That(window.Viewport.IsOverlay && window.Viewport.Zoom == zoom, "Выбор слоя сбросил просмотр.");
        window.OpacitySlider.Value = 0.4;
        Check.That(session.Project.Layers[1].Opacity == 0.4 && window.Viewport.IsOverlay, "Ползунок изменил неверный слой.");
        Check.That(window.Readiness.Text.Contains("×1"), "Не показан масштаб к основе.");
        var path = Check.FilePath("interface.json");
        session.Save(path);
        window.OpenArguments([path]);
        Check.That(!session.IsDirty && window.Viewport.IsOverlay, "Не восстановлен проект из аргумента JSON.");
        var originalCount = session.Project.Layers.Count;
        var data = new DataObject(DataFormats.FileDrop, new[] { Check.FilePath("red.png"), Check.FilePath("blue.png") });
        var drag = Drag(window, data, DragDropEffects.Copy, DragDrop.PreviewDropEvent);
        window.RaiseEvent(drag);
        Check.That(session.Project.Layers.Count == originalCount + 2 && drag.Effects == DragDropEffects.Copy, "Drop не добавил изображения.");
        Check.That(!window.Viewport.IsOverlay, "Добавление оставило устаревшее наложение.");
        Check.That(window.DropHint.Visibility == Visibility.Collapsed, "Подсказка Drop осталась на экране.");
        var mixed = new DataObject(DataFormats.FileDrop, new[] { Check.FilePath("red.png"), path });
        window.RaiseEvent(Drag(window, mixed, DragDropEffects.Copy, DragDrop.PreviewDropEvent));
        Check.That(session.Project.Layers.Count == originalCount + 2, "Неподдерживаемый набор добавлен частично.");
        var textDrag = Drag(window, new DataObject(DataFormats.Text, "text"), DragDropEffects.Copy, DragDrop.PreviewDragOverEvent);
        window.RaiseEvent(textDrag);
        Check.That(textDrag.Effects == DragDropEffects.None, "Принят текст вместо файлов.");
        Layout(window, session);
        session.New();
        window.Close();
    }

    private static void Layout(MainWindow window, ProjectSession session)
    {
        session.Add(Enumerable.Repeat(Check.FilePath("red.png"), 25));
        var root = (FrameworkElement)window.Content;
        foreach (var size in new[] { new Size(984, 660), new Size(764, 580) })
        {
            root.Measure(size);
            root.Arrange(new Rect(size));
            root.UpdateLayout();
            foreach (var element in new FrameworkElement[] { window.LayerSettings, window.RadiusSlider, window.FitButton, window.ModeSelector })
            {
                var bounds = element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));
                Check.That(bounds.Left >= 0 && bounds.Right <= size.Width && bounds.Top >= 0 && bounds.Bottom <= size.Height, "Элемент выходит за границы окна.");
            }
            Check.That(window.LayerList.GetValue(ScrollViewer.VerticalScrollBarVisibilityProperty).Equals(ScrollBarVisibility.Hidden),
                "Видна полоса прокрутки слоёв.");
            var position = window.LayerSettings.TransformToAncestor(root).Transform(new Point());
            window.LayerList.SelectedIndex = window.LayerList.Items.Count - 1;
            window.LayerList.ScrollIntoView(window.LayerList.SelectedItem);
            root.UpdateLayout();
            Check.That(position == window.LayerSettings.TransformToAncestor(root).Transform(new Point()), "Настройки сдвинулись при прокрутке слоёв.");
            window.LayerList.SelectedIndex = 0;
        }
    }

    private static DragEventArgs Drag(Window window, IDataObject data, DragDropEffects effects, RoutedEvent routedEvent)
    {
        var result = (DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs), Flags, null,
            new object[] { data, DragDropKeyStates.None, effects, window, new Point(20, 20) }, CultureInfo.InvariantCulture)!;
        result.RoutedEvent = routedEvent;
        return result;
    }

    public static void Desktop()
    {
        var bitmap = Check.Bitmap(64, 48, Colors.Blue);
        Clipboard.SetImage(bitmap);
        var copied = Clipboard.GetImage();
        Check.That(copied?.PixelWidth == 64 && copied.PixelHeight == 48, "Изображение не восстановилось из буфера обмена.");
        foreach (var (name, expected) in new[]
        {
            ("SaveAction", SaveDecision.Save), ("DiscardAction", SaveDecision.Discard), ("CancelAction", SaveDecision.Cancel)
        })
        {
            var dialog = new AppDialog(null, "Проверка", "Сохранить изменения?", true);
            dialog.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                new Action(() => ((Button)dialog.FindName(name)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent))));
            dialog.ShowDialog();
            Check.That(dialog.Decision == expected, "Подтверждение вернуло неверный результат.");
        }
        var help = new AppDialog(null, "Справка", new string('A', 1000), false);
        Check.That(((ScrollViewer)help.FindName("MessageScroll")).VerticalScrollBarVisibility == ScrollBarVisibility.Hidden,
            "Видна полоса прокрутки справки.");
        help.Close();
    }
}

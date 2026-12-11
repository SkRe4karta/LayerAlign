using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LayerAlign.Core;

namespace LayerAlign.Checks;

internal static class Check
{
    public static string DirectoryPath { get; set; } = "";
    public static int Assertions { get; private set; }
    public static string FilePath(string name) => Path.Combine(DirectoryPath, name);

    public static void That(bool value, string message)
    {
        Assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    public static void Throws<T>(Action operation) where T : Exception
    {
        Assertions++;
        try { operation(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Ожидалось исключение {typeof(T).Name}.");
    }

    public static void Near(ImagePoint actual, ImagePoint expected)
    {
        var tolerance = 1e-8 * Math.Max(1, double.Hypot(expected.X, expected.Y));
        That(double.Hypot(actual.X - expected.X, actual.Y - expected.Y) <= tolerance,
            $"Несовпадение точек {actual} и {expected}.");
    }

    public static BitmapSource Bitmap(int width, int height, Color color, double dpi = 96)
    {
        var pixels = new byte[width * height * 4];
        for (var index = 0; index < pixels.Length; index += 4)
        {
            pixels[index] = color.B;
            pixels[index + 1] = color.G;
            pixels[index + 2] = color.R;
            pixels[index + 3] = color.A;
        }
        var image = BitmapSource.Create(width, height, dpi, dpi, PixelFormats.Bgra32, null, pixels, width * 4);
        image.Freeze();
        return image;
    }

    public static void Write(BitmapSource image, BitmapEncoder encoder, string path)
    {
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    public static Color Pixel(BitmapSource image, int x, int y)
    {
        var converted = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        var pixel = new byte[4];
        converted.CopyPixels(new System.Windows.Int32Rect(x, y, 1, 1), pixel, 4, 0);
        return Color.FromArgb(pixel[3], pixel[2], pixel[1], pixel[0]);
    }

    public static void Mark(ImageLayer layer)
    {
        layer.Point1 = new ImagePoint(4, 4);
        layer.Point2 = new ImagePoint(40, 32);
    }
}

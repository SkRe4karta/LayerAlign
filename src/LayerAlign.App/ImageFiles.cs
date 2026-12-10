using System.IO;
using System.Windows.Media.Imaging;

namespace LayerAlign.App;

internal static class ImageFiles
{
    public const string Filter = "Изображения|*.png;*.jpg;*.jpeg;*.tif;*.tiff;*.heif;*.heic;*.bmp|Все файлы|*.*";
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".tif", ".tiff", ".heif", ".heic", ".bmp"
    };

    public static bool IsSupported(string path) => Extensions.Contains(Path.GetExtension(path));

    public static BitmapSource Load(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var image = decoder.Frames[0];
            image.Freeze();
            return image;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            var extension = Path.GetExtension(path).ToLowerInvariant();
            var hint = extension is ".heif" or ".heic" ? " Проверьте расширения HEIF и HEVC в Windows." : "";
            throw new IOException($"Не удалось открыть «{Path.GetFileName(path)}».{hint}\n{exception.Message}", exception);
        }
    }
}

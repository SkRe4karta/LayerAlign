using System.Globalization;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using LayerAlign.Core;

namespace LayerAlign.App;

internal sealed record LayerEntry(ImageLayer Layer, BitmapSource Thumbnail, string Basis);

public sealed class PointStatusConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        var count = values.Count(value => value is ImagePoint);
        return $"Разметка {count}/2";
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

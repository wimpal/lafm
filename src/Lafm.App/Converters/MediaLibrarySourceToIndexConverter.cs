using System.Globalization;
using System.Windows.Data;
using Lafm.Core.Media;

namespace Lafm.App.Converters;

public sealed class MediaLibrarySourceToIndexConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is MediaLibrarySource source ? (int)source : 0;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is int index ? (MediaLibrarySource)index : MediaLibrarySource.Pc;
}

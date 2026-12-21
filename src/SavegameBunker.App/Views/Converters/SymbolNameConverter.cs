using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Wpf.Ui.Controls;

namespace SavegameBunker.App.Views.Converters;

/// <summary>
/// Turns the icon name a view model carries ("Clock24", "ShieldCheckmark24") into a Fluent symbol. The view models hold
/// names, not <c>SymbolRegular</c>, because they reference no WPF-UI type (APP-02). An empty or unknown name gives no symbol,
/// never an exception: an icon the spec has no word for is blank, not a crash.
/// </summary>
[ValueConversion(typeof(string), typeof(SymbolRegular))]
public sealed class SymbolNameConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string { Length: > 0 } name && Enum.TryParse(name, ignoreCase: false, out SymbolRegular symbol)
            ? symbol
            : SymbolRegular.Empty;

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

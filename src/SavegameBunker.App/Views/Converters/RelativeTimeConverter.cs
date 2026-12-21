using System.Globalization;
using System.Windows.Data;
using SavegameBunker.App.Formatting;

namespace SavegameBunker.App.Views.Converters;

/// <summary>
/// Renders a nullable <see cref="DateTime"/> as elapsed time ("2 hours ago"), for binding
/// alongside a second, converter-less binding to the same property that carries the exact
/// absolute value as a <c>ToolTip</c> (the "relative, exact on hover" rule). Registered once in
/// <c>App.xaml</c> under the key <c>RelTime</c>.
/// </summary>
/// <remarks>
/// The type check targets <see cref="DateTime"/>, the type the bound properties actually carry,
/// not <see cref="DateTimeOffset"/>: a type check against the wrong type fails silently,
/// rendering every relative-time cell blank with no binding error. The wording itself lives in
/// <see cref="RelativeTimeFormat"/>; this class only supplies "now" from <see cref="Clock"/>.
/// A value of kind <see cref="DateTimeKind.Utc"/> (Core's <c>LastWriteUtc</c> times) is converted to
/// the clock's local zone first; any other kind is taken as local already (<c>ArchiveName.TakenAt</c>).
/// </remarks>
[ValueConversion(typeof(DateTime?), typeof(string))]
public sealed class RelativeTimeConverter : IValueConverter
{
    /// <summary>
    /// Where "now" comes from. XAML creates the converter with no arguments, so the default is the
    /// system clock; tests set a fake one.
    /// </summary>
    public TimeProvider Clock { get; set; } = TimeProvider.System;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is DateTime then
            ? RelativeTimeFormat.Describe(
                then.Kind == DateTimeKind.Utc ? TimeZoneInfo.ConvertTimeFromUtc(then, Clock.LocalTimeZone) : then,
                Clock.GetLocalNow().DateTime,
                culture)
            : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

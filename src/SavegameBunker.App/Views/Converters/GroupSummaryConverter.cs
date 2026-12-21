using System.Globalization;
using System.Windows.Data;
using SavegameBunker.App.ViewModels;

namespace SavegameBunker.App.Views.Converters;

/// <summary>
/// Finds the <see cref="GroupSummary"/> of a collection-view group: the header of a group gets the name, the count and the
/// fold state from the list view model, which owns them, instead of computing a second count in the view. The first value
/// is the group's name (the <see cref="GameGroup"/> the list groups on), the second the list's summaries.
/// </summary>
public sealed class GroupSummaryConverter : IMultiValueConverter
{
    /// <inheritdoc />
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values is [GameGroup group, IReadOnlyList<GroupSummary> summaries])
        {
            foreach (GroupSummary summary in summaries)
            {
                if (summary.Group == group)
                {
                    return summary;
                }
            }
        }

        // A header whose group the list no longer has shows nothing for a moment; the next change of the summaries sets it.
        return Binding.DoNothing;
    }

    /// <inheritdoc />
    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

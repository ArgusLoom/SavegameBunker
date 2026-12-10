using System.Reflection;
using SavegameBunker.Core.Tests.Guards;

namespace SavegameBunker.App.Tests;

/// <summary>
/// The resolve guard for <c>build/BannedSymbols.Ui.txt</c> (ARCH-05). The list names WPF types, which
/// load only on Windows with the desktop framework, so Core.Tests cannot resolve it and this project
/// does. The entry parser is shared with Core.Tests through linked source files.
/// </summary>
public sealed class UiBanListGuardTests
{
    [Fact]
    public void Every_entry_of_the_Ui_list_resolves()
    {
        IReadOnlyList<BanEntry> entries = BanEntry.LoadFile(Path.Combine(BanEntry.BuildFolder, "BannedSymbols.Ui.txt"));
        Assert.NotEmpty(entries);

        // MessageBox lives in PresentationFramework, Dispatcher in WindowsBase and Binding in
        // PresentationFramework; the runtime folder adds the base class library.
        IReadOnlyList<Assembly> assemblies =
        [
            .. BanEntry.RuntimeAssemblies(),
            typeof(System.Windows.MessageBox).Assembly,
            typeof(System.Windows.Threading.Dispatcher).Assembly,
            typeof(System.Windows.Data.Binding).Assembly,
        ];

        IReadOnlyList<string> unresolved = [.. entries.Where(entry => !entry.Resolves(assemblies)).Select(entry => entry.ToString())];
        Assert.True(unresolved.Count == 0, "Entries that resolve to no symbol:" + Environment.NewLine + string.Join(Environment.NewLine, unresolved));
    }
}

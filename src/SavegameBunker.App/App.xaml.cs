using System.Windows;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Views;

namespace SavegameBunker.App;

/// <summary>
/// The application object and the only composition root: it builds the engine through
/// <see cref="AppComposition.CreateEngine"/> and shows the main window.
/// </summary>
public sealed partial class App : Application
{
    /// <inheritdoc />
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        MainWindow = new MainWindow(AppComposition.CreateEngine());
        MainWindow.Show();
    }
}

using System.Globalization;
using System.Text;
using System.Windows;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Views;

namespace SavegameBunker.App;

/// <summary>
/// The application object and the only composition root: it builds the engine through
/// <see cref="AppComposition.CreateEngine"/> and shows the main window.
/// </summary>
public sealed partial class App : Application
{
    /// <inheritdoc />
    /// <remarks>
    /// The try/catch is a last resort for genuinely unexpected failures, not the normal error route:
    /// no window exists yet, so the failure is shown through <see cref="StartupErrorBox"/> (OD22)
    /// and the process exits with code 1.
    /// </remarks>
    protected override void OnStartup(StartupEventArgs e)
    {
        try
        {
            base.OnStartup(e);

            MainWindow = new MainWindow(AppComposition.CreateEngine());
            MainWindow.Show();
        }
        catch (Exception ex)
        {
            StartupErrorBox.Show(
                Strings.StartupFailedCaption,
                string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.StartupFailedText), ex.Message));
            Shutdown(1);
        }
    }
}

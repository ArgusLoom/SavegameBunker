using System.Windows;
using SavegameBunker.App.Properties;
using SavegameBunker.Core;

namespace SavegameBunker.App.Views;

/// <summary>
/// The main window. It has no content yet; phase 7 builds the real UI on the engine it holds.
/// </summary>
public sealed partial class MainWindow : Window
{
    /// <summary>Creates the window over the engine the composition root built.</summary>
    internal MainWindow(EngineServices engine)
    {
        ArgumentNullException.ThrowIfNull(engine);
        Engine = engine;
        InitializeComponent();
        Title = Strings.MainWindowTitle;
    }

    /// <summary>The engine this window drives.</summary>
    internal EngineServices Engine { get; }
}

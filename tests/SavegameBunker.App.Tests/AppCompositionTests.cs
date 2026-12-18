using System.IO;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.Core;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Logging;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.Tests;

/// <summary>
/// The App hands the machine's Known Folders to Core and Core uses them: the engine the one
/// wiring function builds expands <c>%DOCUMENTS%</c> to this machine's Documents folder.
/// </summary>
public sealed class AppCompositionTests
{
    [Fact]
    public void Engine_resolves_documents_template_to_the_machines_documents_folder()
    {
        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrEmpty(documents))
            Assert.Skip("platform: known-folder Documents does not resolve on this machine");

        Result<string> resolved = AppComposition.CreateEngine().Paths.Resolve("%DOCUMENTS%/x", null);

        Assert.True(resolved.IsSuccess, resolved.Error?.ToString());
        Assert.Equal(Path.Combine(documents, "x"), resolved.Value);
    }

    [Fact]
    public void Engine_is_wired_with_the_windows_implementations_the_system_clock_and_the_apps_locations()
    {
        EngineServices engine = AppComposition.CreateEngine();

        Assert.IsType<WindowsPathCanonicalizer>(engine.Canonicalizer);
        Assert.IsType<PhysicalFileOperations>(engine.FileOperations);
        Assert.Same(TimeProvider.System, engine.Clock);
        Assert.Equal(AppContext.BaseDirectory, engine.Locations.ExeDirectory);
        Assert.Equal(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SavegameBunker"),
            engine.Locations.LocalDataRoot);
    }

    [Fact]
    public void Engine_keeps_the_restore_journals_in_the_local_data_folder_of_the_user()
    {
        EngineServices engine = AppComposition.CreateEngine();

        Assert.Equal(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SavegameBunker", "journals"),
            engine.Journals.Folder);
    }

    [Fact]
    public void The_settings_file_and_the_log_are_built_over_the_locations_and_the_file_operations_of_the_engine()
    {
        using AppWorld world = AppWorld.Create();

        Assert.Equal(Path.Combine(world.Engine.Locations.LocalDataRoot, "settings.json"), world.SettingsFile);
        Assert.Equal(Path.Combine(world.Engine.Locations.LocalDataRoot, "logs"), world.Log.Folder);
        Assert.StartsWith(world.Root, world.SettingsFile, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_shipped_composition_puts_the_settings_and_the_log_in_the_per_user_data_folder_and_starts_at_info()
    {
        AppServices services = AppComposition.CreateServices();

        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SavegameBunker");
        Assert.Equal(Path.Combine(root, "settings.json"), services.Settings.FilePath);
        Assert.Equal(Path.Combine(root, "logs"), services.Log.Folder);
        Assert.Equal(LogLevel.Info, services.Log.Level);

    }
}

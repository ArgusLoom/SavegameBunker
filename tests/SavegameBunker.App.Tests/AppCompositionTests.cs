using System.IO;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.Core;
using SavegameBunker.Core.IO;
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
}

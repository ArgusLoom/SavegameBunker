using System.IO;
using SavegameBunker.App.Infrastructure;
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
}

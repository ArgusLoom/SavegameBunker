namespace SavegameBunker.Core.Tests.IO;

/// <summary>
/// A scratch folder under the system temp path, removed on dispose. The tests that use it build their
/// own layouts with plain <see cref="Directory"/> and <see cref="File"/> calls; the folder is the only
/// thing they must never leave behind.
/// </summary>
public sealed class TempFolder : IDisposable
{
    public TempFolder()
    {
        Root = Path.Combine(Path.GetTempPath(), "sgb-core-tests-" + Guid.NewGuid().ToString("N")[..12]);
        Directory.CreateDirectory(Root);
    }

    /// <summary>The absolute path of the scratch folder.</summary>
    public string Root { get; }

    /// <summary>Combines <paramref name="parts"/> below <see cref="Root"/>.</summary>
    public string Combine(params string[] parts) => Path.Combine([Root, .. parts]);

    public void Dispose()
    {
        try
        {
            ClearReadOnly(Root);
            Directory.Delete(Root, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A leftover scratch folder under the temp path is not a test failure.
        }
    }

    private static void ClearReadOnly(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }
    }
}

// Category: async ZIP overload. Expected violation: line 9, ZipFile.CreateFromDirectoryAsync.
namespace Fixture;
using System.IO.Compression;
internal static class AsyncZip
{
    internal static Task Run()
    {
        // The next line is the one the ban must flag.
        return ZipFile.CreateFromDirectoryAsync("a", "b.zip", CancellationToken.None);
    }
}

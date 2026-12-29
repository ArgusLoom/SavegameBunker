using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Restore;

/// <summary>
/// The folders of ZIP entry names, each stored once as a name below its parent and compared like
/// <see cref="WindowsPathComparer"/>. A text per parent path would grow with the square of the depth, and a small archive
/// with very deep names would use up the memory (BHV-RESTORE-165).
/// </summary>
internal sealed class FolderTree
{
    private const int Root = 0;

    private readonly Dictionary<(int Parent, string Name), int> _folders = [];

    /// <summary>Adds the folders above the last part of <paramref name="key"/> and returns their numbers, outermost first.</summary>
    public List<int> AddFoldersOf(string key)
    {
        List<int> folders = [];
        int parent = Root;
        foreach (string name in key.Split('/')[..^1])
        {
            (int, string) child = (parent, WindowsPathComparer.Canonical(name));
            if (!_folders.TryGetValue(child, out int folder))
            {
                folder = _folders.Count + 1;
                _folders.Add(child, folder);
            }

            folders.Add(folder);
            parent = folder;
        }

        return folders;
    }

    /// <summary>The number of the folder that the whole <paramref name="key"/> names, or null when no added key lies below it.</summary>
    public int? Find(string key)
    {
        int parent = Root;
        foreach (string name in key.Split('/'))
        {
            if (!_folders.TryGetValue((parent, WindowsPathComparer.Canonical(name)), out parent))
            {
                return null;
            }
        }

        return parent;
    }
}

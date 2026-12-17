using SavegameBunker.Core.IO;

namespace SavegameBunker.Core.Settings;

/// <summary>Skeleton for the red phase.</summary>
public sealed class SettingsStore
{
    private readonly IFileOperations _files;

    public SettingsStore(IFileOperations files, AppLocations locations)
    {
        ArgumentNullException.ThrowIfNull(locations);
        _files = files;
        FilePath = Path.Combine(locations.LocalDataRoot, "settings.json");
    }

    public string FilePath { get; }

    public Task<SettingsLoad> LoadAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new SettingsLoad(SettingsData.Default, _files is null, []));

    public Task<bool> SaveAsync(SettingsData data, CancellationToken cancellationToken) =>
        Task.FromResult(FilePath.Length < 0);
}

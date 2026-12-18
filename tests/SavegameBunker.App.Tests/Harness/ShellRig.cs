using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.ViewModels;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>Builds a <see cref="ShellViewModel"/> the way the tests of the view models want it, so a new constructor argument is added in one place.</summary>
internal static class ShellRig
{
    /// <summary>A shell over <paramref name="engine"/> with a recording platform and fake dialogs, over one command gate.</summary>
    public static ShellViewModel Create(
        IShellEngine engine,
        IUiDispatcher ui,
        TimeProvider clock,
        string catalogPath,
        IShellPlatform? platform = null,
        CommandGate? gate = null,
        IShellDialogs? dialogs = null,
        SettingsKeeper? settings = null,
        SavegameBunker.Core.Logging.FileLog? log = null)
    {
        CommandGate shared = gate ?? new CommandGate();
        return new ShellViewModel(engine, ui, clock, catalogPath, platform ?? new FakePlatform(), shared, dialogs ?? new FakeDialogs(shared), settings, log);
    }
}

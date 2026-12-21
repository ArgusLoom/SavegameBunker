using System.Reflection;
using System.Windows;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>
/// The test host borrows the App's resources and must never start the app itself. WPF raises Startup from the Application
/// constructor once the dispatcher runs, so a host that ran the real start got the real log, settings and single-instance guard
/// of the machine; with the player's own copy open it was turned away and shut down, taking every later window test with it.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class StaHostTests(StaHost host)
{
    [Fact]
    [Trait("Behavior", "BHV-UI-253")]
    public async Task The_host_has_the_resources_of_the_app_but_never_ran_its_start()
    {
        // The start keeps the engine it built in this field; a host that never ran the start has none.
        (bool hasResources, object? engine) = await host.InvokeAsync(() =>
        {
            var app = (App)Application.Current;
            return (app.Resources.MergedDictionaries.Count > 0, typeof(App).GetField("_engine", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(app));
        });

        Assert.True(hasResources);
        Assert.Null(engine);
    }
}

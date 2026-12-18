using System.Windows;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>
/// One STA thread with the app's one <see cref="Application"/> and its dictionaries, for the whole test run:
/// WPF controls refuse another thread, and a second <c>Application</c> in one process throws (RESEARCH
/// pitfall 12). Tests move onto the thread with <see cref="InvokeAsync(Func{Task})"/>; windows are shown off screen.
/// </summary>
public sealed class StaHost : IAsyncLifetime
{
    private Application? _application;
    private Thread? _thread;

    /// <summary>The binding errors WPF traced since a test last called <see cref="BindingErrorTrace.Clear"/>.</summary>
    internal BindingErrorTrace Binding { get; private set; } = null!;

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        var ready = new TaskCompletionSource<Application>(TaskCreationOptions.RunContinuationsAsynchronously);
        _thread = new Thread(() =>
        {
            try
            {
                // The App's own class: its App.xaml carries the theme, the controls and the styles the window needs.
                var application = new global::SavegameBunker.App.App { ShutdownMode = ShutdownMode.OnExplicitShutdown, ResourcesOnly = true };
                application.InitializeComponent();
                Binding = BindingErrorTrace.Attach();
                ready.SetResult(application);
                System.Windows.Threading.Dispatcher.Run();
            }
#pragma warning disable CA1031 // Any failure to start the host must reach the awaiting test, whatever its type.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                ready.TrySetException(ex);
            }
        })
        {
            IsBackground = true,
            Name = "StaHost",
        };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        _application = await ready.Task;
    }

    /// <summary>Runs <paramref name="work"/> on the STA thread and returns when it has finished.</summary>
    public async Task InvokeAsync(Func<Task> work) =>
        await await _application!.Dispatcher.InvokeAsync(work);

    /// <summary>Runs <paramref name="work"/> on the STA thread and returns when it has finished.</summary>
    public async Task InvokeAsync(Action work) =>
        await _application!.Dispatcher.InvokeAsync(work);

    /// <summary>Runs <paramref name="work"/> on the STA thread and returns its result.</summary>
    public async Task<T> InvokeAsync<T>(Func<T> work) =>
        await _application!.Dispatcher.InvokeAsync(work);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_application is not null)
        {
            await _application.Dispatcher.InvokeAsync(() => _application.Shutdown());
        }

        _thread?.Join(TimeSpan.FromSeconds(10));
    }
}

/// <summary>The collection that shares one <see cref="StaHost"/>; its tests run one after another.</summary>
[CollectionDefinition(Name)]
public sealed class StaFixtureDefinition : ICollectionFixture<StaHost>
{
    /// <summary>The collection name a window test class names in <c>[Collection]</c>.</summary>
    public const string Name = "sta";
}

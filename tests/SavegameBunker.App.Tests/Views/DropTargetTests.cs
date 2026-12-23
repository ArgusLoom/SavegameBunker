using System.Runtime.InteropServices;
using System.Windows;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;

namespace SavegameBunker.App.Tests.Views;

/// <summary>APP-13: what a drag over the window may do, and when its answer still counts.</summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class DropTargetTests(StaHost host)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Behavior", "BHV-UI-269")]
    public async Task A_folder_is_accepted_only_after_the_check_answered()
    {
        var rig = new Rig();
        ManualResetEventSlim hold = rig.Check.Hold("D:/Saves");

        Task entered = rig.Target.EnterAsync(["D:/Saves"]);
        rig.Target.Over();
        rig.Ui.RunPending();
        rig.AssertNotShown();

        hold.Set();
        await entered.WaitAsync(Timeout, Ct);
        rig.Ui.RunPending();
        rig.AssertShown("D:/Saves");
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-269")]
    public async Task The_folder_check_does_not_run_on_the_window_thread()
    {
        var rig = new Rig();
        int window = 0;

        await host.InvokeAsync(async () =>
        {
            window = Environment.CurrentManagedThreadId;
            await rig.Target.EnterAsync(["D:/Saves"]);
        });
        Assert.Equal(1, rig.Check.Calls);
        Assert.NotEqual(window, rig.Check.Thread);

        await host.InvokeAsync(async () => await rig.Target.DropAsync(["D:/Saves"]));
        Assert.Equal(2, rig.Check.Calls);
        Assert.NotEqual(window, rig.Check.Thread);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-269")]
    public async Task A_refused_payload_shows_nothing_and_adds_nothing()
    {
        var rig = new Rig();

        await rig.EnterAsync("D:/One", "D:/Two");
        rig.Target.Over();
        rig.AssertNotShown();
        await rig.DropAsync("D:/One", "D:/Two");

        Assert.Empty(rig.Added);
    }

    [Theory]
    [InlineData("a dialog is open")]
    [InlineData("a backup runs")]
    [Trait("Behavior", "BHV-UI-269")]
    public async Task While_Add_game_is_off_a_folder_shows_nothing_and_a_drop_adds_nothing(string why)
    {
        var rig = new Rig();
        void SetBusy(bool busy)
        {
            if (why == "a dialog is open")
            {
                rig.Gate.SetDialogOpen(busy);
            }
            else
            {
                rig.Gate.Refresh(new OperationState(
                    busy ? 1 : 2, null, busy ? OperationKind.Backup : null, busy ? QueuePhase.Running : QueuePhase.Idle, null, false, null));
            }
        }

        SetBusy(true);
        await rig.EnterAsync("D:/Saves");
        rig.AssertNotShown();
        await rig.DropAsync("D:/Saves");
        Assert.Empty(rig.Added);

        // The rule is read again on every move of the pointer, in both directions.
        await rig.EnterAsync("D:/Saves");
        SetBusy(false);
        rig.Target.Over();
        rig.AssertShown("D:/Saves");
        SetBusy(true);
        rig.Target.Over();
        rig.AssertNotShown();
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-269")]
    public async Task Leave_ends_the_drag_and_an_answer_that_comes_after_it_shows_nothing()
    {
        var rig = new Rig();
        await rig.EnterAsync("D:/Saves");
        rig.Target.Leave();
        rig.Ui.RunPending();
        rig.AssertNotShown();
        rig.Target.Over();
        rig.AssertNotShown();

        ManualResetEventSlim hold = rig.Check.Hold("D:/Late");
        Task entered = rig.Target.EnterAsync(["D:/Late"]);
        rig.Target.Leave();
        rig.Ui.RunPending();
        hold.Set();
        await entered.WaitAsync(Timeout, Ct);
        rig.Ui.RunPending();
        rig.AssertNotShown();
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-269")]
    public async Task An_answer_that_is_waiting_when_the_pointer_leaves_shows_nothing()
    {
        var rig = new Rig();
        await rig.Target.EnterAsync(["D:/Saves"]).WaitAsync(Timeout, Ct);
        List<bool> shown = [];
        rig.Target.PropertyChanged += (_, _) => shown.Add(rig.Target.IsOverlayShown);

        // The answer is posted, the window has not taken it yet.
        rig.Target.Leave();
        rig.Ui.RunPending();

        rig.AssertNotShown();
        Assert.DoesNotContain(true, shown);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-269")]
    public async Task A_move_from_one_part_of_the_window_to_another_keeps_the_overlay_and_checks_once()
    {
        var rig = new Rig();
        await rig.EnterAsync("D:/Saves");
        List<bool> shown = [];
        rig.Target.PropertyChanged += (_, _) => shown.Add(rig.Target.IsOverlayShown);

        // WPF says Leave for the part the pointer left and Enter for the next one, in one call.
        rig.Target.Leave();
        Task entered = rig.Target.EnterAsync(["D:/Saves"]);
        rig.Ui.RunPending();

        rig.AssertShown("D:/Saves");
        Assert.DoesNotContain(false, shown);
        Assert.True(entered.IsCompletedSuccessfully);
        Assert.Equal(1, rig.Check.Calls);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-269")]
    public async Task The_answer_for_an_earlier_drag_does_not_count_for_a_newer_one()
    {
        var rig = new Rig();
        ManualResetEventSlim first = rig.Check.Hold("D:/First");
        Task earlier = rig.Target.EnterAsync(["D:/First"]);
        rig.Target.Leave();
        rig.Ui.RunPending();

        await rig.EnterAsync("D:/One", "D:/Two");
        first.Set();
        await earlier.WaitAsync(Timeout, Ct);
        rig.Ui.RunPending();
        rig.AssertNotShown();

        rig.Target.Leave();
        rig.Ui.RunPending();
        ManualResetEventSlim second = rig.Check.Hold("D:/Second");
        earlier = rig.Target.EnterAsync(["D:/Second"]);
        rig.Target.Leave();
        rig.Ui.RunPending();
        await rig.EnterAsync("D:/Third");
        second.Set();
        await earlier.WaitAsync(Timeout, Ct);
        rig.Ui.RunPending();
        rig.AssertShown("D:/Third");
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-269")]
    public async Task A_drop_hides_the_overlay_at_once_and_adds_the_folder_after_the_second_check()
    {
        var rig = new Rig();
        await rig.EnterAsync("D:/Saves");
        ManualResetEventSlim hold = rig.Check.Hold("D:/Saves");

        Task dropped = rig.Target.DropAsync(["D:/Saves"]);
        rig.AssertNotShown();
        Assert.Empty(rig.Added);

        // The next drag does not take the drop back.
        await rig.EnterAsync("D:/One", "D:/Two");
        hold.Set();
        await dropped.WaitAsync(Timeout, Ct);
        rig.Ui.RunPending();

        Assert.Equal(["D:/Saves"], rig.Added);
        Assert.Equal(3, rig.Check.Calls);
        rig.AssertNotShown();
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-269")]
    public async Task An_answer_that_comes_after_the_drop_shows_nothing()
    {
        var rig = new Rig();
        ManualResetEventSlim hold = rig.Check.Hold("D:/Saves");
        Task entered = rig.Target.EnterAsync(["D:/Saves"]);
        Task dropped = rig.Target.DropAsync(["D:/Saves"]);

        hold.Set();
        await Task.WhenAll(entered, dropped).WaitAsync(Timeout, Ct);
        rig.Ui.RunPending();

        rig.AssertNotShown();
        Assert.Equal(["D:/Saves"], rig.Added);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-269")]
    public void The_paths_of_a_payload_are_its_file_drop_and_a_payload_that_fails_has_none()
    {
        string[] files = ["D:/Saves"];
        Assert.Equal<IEnumerable<string>?>(files, DropTarget.PathsOf(new DataObject(DataFormats.FileDrop, files)));
        Assert.Null(DropTarget.PathsOf(new DataObject(DataFormats.UnicodeText, "D:/Saves")));
        Assert.Null(DropTarget.PathsOf(new FailingData()));
    }

    // The folder check of a test: it takes any one path for a folder, and it can be held back.
    private sealed class Check
    {
        private readonly Dictionary<string, ManualResetEventSlim> _holds = [];
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        public int Thread { get; private set; }

        public ManualResetEventSlim Hold(string path) => _holds[path] = new ManualResetEventSlim();

        public string? Run(string[]? paths)
        {
            Interlocked.Increment(ref _calls);
            Thread = Environment.CurrentManagedThreadId;
            if (paths is not [var path])
            {
                return null;
            }

            if (_holds.TryGetValue(path, out ManualResetEventSlim? hold))
            {
                Assert.True(hold.Wait(Timeout));
            }

            return path;
        }
    }

    // A drop target over an Add command that is gated as the one of the shell is.
    private sealed class Rig
    {
        public Rig()
        {
            Command = Gate.MakeStart<string>(folder => Added.Add(folder!));
            Target = new DropTarget(Command, Ui, Check.Run);
        }

        public CommandGate Gate { get; } = new();

        public ManualDispatcher Ui { get; } = new();

        public Check Check { get; } = new();

        public List<string> Added { get; } = [];

        public System.Windows.Input.ICommand Command { get; }

        public DropTarget Target { get; }

        public async Task EnterAsync(params string[] paths)
        {
            await Target.EnterAsync(paths).WaitAsync(Timeout, Ct);
            Ui.RunPending();
        }

        public async Task DropAsync(params string[] paths)
        {
            await Target.DropAsync(paths).WaitAsync(Timeout, Ct);
            Ui.RunPending();
        }

        public void AssertShown(string folder)
        {
            Assert.True(Target.Accepts);
            Assert.True(Target.IsOverlayShown);
            Assert.Equal(folder, Target.OverlayPath);
        }

        public void AssertNotShown()
        {
            Assert.False(Target.Accepts);
            Assert.False(Target.IsOverlayShown);
            Assert.Equal(string.Empty, Target.OverlayPath);
        }
    }

    // A payload of another program that says it has files and then fails to hand them over.
#pragma warning disable CA2201 // The exception a payload of another program raises is what this stands in for.
    private sealed class FailingData : IDataObject
    {
        public object GetData(string format) => throw new COMException("The data is gone.");

        public object GetData(Type format) => throw new COMException("The data is gone.");

        public object GetData(string format, bool autoConvert) => throw new COMException("The data is gone.");

        public bool GetDataPresent(string format) => true;

        public bool GetDataPresent(Type format) => true;

        public bool GetDataPresent(string format, bool autoConvert) => true;

        public string[] GetFormats() => [DataFormats.FileDrop];

        public string[] GetFormats(bool autoConvert) => GetFormats();

        public void SetData(object data) => throw new NotSupportedException();

        public void SetData(string format, object data) => throw new NotSupportedException();

        public void SetData(Type format, object data) => throw new NotSupportedException();

        public void SetData(string format, object data, bool autoConvert) => throw new NotSupportedException();
    }
#pragma warning restore CA2201
}

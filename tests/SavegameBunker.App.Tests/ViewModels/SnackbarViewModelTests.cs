using Microsoft.Extensions.Time.Testing;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>APP-12, UI-SPEC section 12.6: six seconds on the injected clock, stopped by the pointer or the focus, replaced by a new message.</summary>
public sealed class SnackbarViewModelTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));
    private readonly ManualDispatcher _ui = new();

    private SnackbarViewModel Create() => new(_clock, _ui);

    private void Advance(double seconds)
    {
        _clock.Advance(TimeSpan.FromSeconds(seconds));
        _ui.RunPending();
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-149")]
    public void A_message_closes_after_six_seconds_and_not_before()
    {
        using SnackbarViewModel snackbar = Create();
        snackbar.Show("Backed up Alpha Quest");

        Assert.True(snackbar.IsVisible);
        Assert.Equal("Backed up Alpha Quest", snackbar.Text);
        Advance(5.9);
        Assert.True(snackbar.IsVisible);
        Advance(0.1);
        Assert.False(snackbar.IsVisible);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-149")]
    public void The_pointer_over_the_bar_stops_the_clock_and_leaving_lets_what_was_left_run_out()
    {
        using SnackbarViewModel snackbar = Create();
        snackbar.Show("Backed up Alpha Quest");

        Advance(5);
        snackbar.SetHover(true);
        Advance(15);
        Assert.True(snackbar.IsVisible);

        snackbar.SetHover(false);
        Advance(0.9);
        Assert.True(snackbar.IsVisible);
        Advance(0.1);
        Assert.False(snackbar.IsVisible);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-149")]
    public void Keyboard_focus_stops_the_clock_too_and_the_bar_stays_while_either_holds()
    {
        using SnackbarViewModel snackbar = Create();
        snackbar.Show("Backed up Alpha Quest");

        snackbar.SetFocus(true);
        snackbar.SetHover(true);
        Advance(30);
        snackbar.SetHover(false);
        Advance(30);
        Assert.True(snackbar.IsVisible);

        snackbar.SetFocus(false);
        Advance(6);
        Assert.False(snackbar.IsVisible);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-149")]
    public void A_new_message_replaces_the_old_one_and_starts_the_six_seconds_again()
    {
        using SnackbarViewModel snackbar = Create();
        snackbar.Show("First");
        Advance(5);

        snackbar.Show("Second");
        Advance(5);

        Assert.True(snackbar.IsVisible);
        Assert.Equal("Second", snackbar.Text);
        Advance(1);
        Assert.False(snackbar.IsVisible);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-149")]
    public void The_action_runs_once_and_closes_the_bar_and_the_dismiss_button_closes_it_without_running_it()
    {
        using SnackbarViewModel snackbar = Create();
        int ran = 0;
        snackbar.Show("Already backed up", "Back up anyway", () => ran++);
        Assert.Equal("Back up anyway", snackbar.ActionText);

        snackbar.ActionCommand.Execute(null);
        Assert.Equal(1, ran);
        Assert.False(snackbar.IsVisible);

        snackbar.Show("Already backed up", "Back up anyway", () => ran++);
        snackbar.DismissCommand.Execute(null);
        Assert.False(snackbar.IsVisible);
        Assert.Equal(1, ran);

        snackbar.Show("Nothing to follow up");
        Assert.Null(snackbar.ActionText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-149")]
    public void The_end_of_an_old_timer_does_not_close_a_newer_message()
    {
        using SnackbarViewModel snackbar = Create();
        snackbar.Show("First");
        Advance(5.99);
        snackbar.Show("Second");

        // The first message's timer was due 10 ms later; whatever it posted must not touch the second.
        Advance(0.02);
        Assert.True(snackbar.IsVisible);
        Assert.Equal("Second", snackbar.Text);
    }
}

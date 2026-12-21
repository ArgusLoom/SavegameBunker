using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.Infrastructure;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The one snackbar of the window: a short message at the bottom centre with at most one follow-up (UI-SPEC section 12.6). It is
/// shown for six seconds, the clock stops while the pointer is over it or it has keyboard focus, and a new message replaces the
/// old one and starts over. The timer is a <see cref="TimeProvider"/> timer, so a test moves time with a fake clock; the library's own
/// timeout is not used because it cannot pause.
/// </summary>
internal sealed partial class SnackbarViewModel : ObservableObject, IDisposable
{
    /// <summary>How long a message stays when nobody points at it.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(6);

    private readonly TimeProvider _clock;
    private readonly IUiDispatcher _ui;
    private readonly object _lock = new();
    private ITimer? _timer;
    private Action? _action;
    private TimeSpan _remaining;
    private DateTimeOffset _startedAt;
    private bool _hover;
    private bool _focus;
    private int _generation;

    /// <summary>Creates the snackbar; <paramref name="ui"/> carries the end of the timer to the UI thread.</summary>
    public SnackbarViewModel(TimeProvider clock, IUiDispatcher ui)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(ui);
        _clock = clock;
        _ui = ui;
        ActionCommand = new RelayCommand(RunAction);
        DismissCommand = new RelayCommand(Dismiss);
    }

    /// <summary>True while a message is shown.</summary>
    [ObservableProperty]
    public partial bool IsVisible { get; private set; }

    /// <summary>The message.</summary>
    [ObservableProperty]
    public partial string Text { get; private set; } = string.Empty;

    /// <summary>The label of the follow-up, or null when the message has none.</summary>
    [ObservableProperty]
    public partial string? ActionText { get; private set; }

    /// <summary>Runs the follow-up and closes the message.</summary>
    public RelayCommand ActionCommand { get; }

    /// <summary>Closes the message (the × button and Esc).</summary>
    public RelayCommand DismissCommand { get; }

    /// <summary>Shows <paramref name="text"/> in place of the message that is shown, with an optional follow-up. Call it on the UI thread.</summary>
    public void Show(string text, string? actionText = null, Action? action = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        lock (_lock)
        {
            _generation++;
            StopTimer();
            _action = actionText is null ? null : action;
            _remaining = Lifetime;
        }

        Text = text;
        ActionText = actionText;
        IsVisible = true;
        lock (_lock)
        {
            StartTimerUnlessPaused();
        }
    }

    /// <summary>Closes the message at once.</summary>
    public void Dismiss()
    {
        lock (_lock)
        {
            _generation++;
            StopTimer();
            _action = null;
        }

        IsVisible = false;
    }

    /// <summary>Tells the snackbar whether the pointer is over it; the clock stops while it is.</summary>
    public void SetHover(bool isOver)
    {
        lock (_lock)
        {
            _hover = isOver;
            PauseOrResume();
        }
    }

    /// <summary>Tells the snackbar whether it has keyboard focus; the clock stops while it has.</summary>
    public void SetFocus(bool hasFocus)
    {
        lock (_lock)
        {
            _focus = hasFocus;
            PauseOrResume();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_lock)
        {
            _generation++;
            StopTimer();
        }
    }

    private void RunAction()
    {
        Action? action = _action;
        Dismiss();
        action?.Invoke();
    }

    // Under the lock. A pause keeps what is left of the six seconds; leaving starts a timer for exactly that.
    private void PauseOrResume()
    {
        if (!IsVisible)
        {
            return;
        }

        if (_hover || _focus)
        {
            if (_timer is not null)
            {
                _remaining -= _clock.GetUtcNow() - _startedAt;
                StopTimer();
            }
        }
        else if (_timer is null)
        {
            StartTimerUnlessPaused();
        }
    }

    // Under the lock.
    private void StartTimerUnlessPaused()
    {
        if (_hover || _focus)
        {
            return;
        }

        int generation = _generation;
        _startedAt = _clock.GetUtcNow();
        _timer = _clock.CreateTimer(_ => _ui.Post(() => Expire(generation)), null, _remaining < TimeSpan.Zero ? TimeSpan.Zero : _remaining, Timeout.InfiniteTimeSpan);
    }

    private void Expire(int generation)
    {
        lock (_lock)
        {
            if (generation != _generation)
            {
                return;
            }
        }

        Dismiss();
    }

    // Under the lock.
    private void StopTimer()
    {
        _timer?.Dispose();
        _timer = null;
    }
}

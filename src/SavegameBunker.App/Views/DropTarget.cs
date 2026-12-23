using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using SavegameBunker.App.Infrastructure;

namespace SavegameBunker.App.Views;

#pragma warning disable CA1822 // Stub of the failing test run.

/// <summary>The drag and drop decisions of the window.</summary>
internal sealed class DropTarget : ObservableObject
{
    public DropTarget(ICommand add, IUiDispatcher ui, Func<string[]?, string?>? check = null)
    {
    }

    public bool Accepts => false;

    public bool IsOverlayShown => false;

    public string OverlayPath => string.Empty;

    public static string[]? PathsOf(IDataObject data) => null;

    public Task EnterAsync(string[]? paths) => Task.CompletedTask;

    public void Over()
    {
    }

    public void Leave()
    {
    }

    public Task DropAsync(string[]? paths) => Task.CompletedTask;
}

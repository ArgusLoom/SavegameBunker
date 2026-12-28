using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>Small helpers for window tests: finding a named element, counting realised containers, letting WPF finish its layout.</summary>
internal static class Visuals
{
    /// <summary>The first element of the visual and logical tree below <paramref name="root"/> that has <paramref name="name"/>, or null.</summary>
    public static T? Find<T>(DependencyObject root, string name)
        where T : FrameworkElement
    {
        ArgumentNullException.ThrowIfNull(root);
        return All(root).OfType<T>().FirstOrDefault(element => element.Name == name);
    }

    /// <summary>Like <see cref="Find{T}"/>, but a missing element fails the test with its name.</summary>
    public static T Get<T>(DependencyObject root, string name)
        where T : FrameworkElement =>
        Find<T>(root, name) ?? throw new InvalidOperationException($"No {typeof(T).Name} named '{name}' in the window.");

    /// <summary>Every element of the visual tree below <paramref name="root"/>, the root first.</summary>
    public static IEnumerable<DependencyObject> All(DependencyObject root)
    {
        Stack<DependencyObject> pending = new();
        pending.Push(root);
        while (pending.Count > 0)
        {
            DependencyObject current = pending.Pop();
            yield return current;
            if (current is Visual or System.Windows.Media.Media3D.Visual3D)
            {
                int count = VisualTreeHelper.GetChildrenCount(current);
                for (int i = count - 1; i >= 0; i--)
                {
                    pending.Push(VisualTreeHelper.GetChild(current, i));
                }
            }
        }
    }

    /// <summary>True when the row that holds <paramref name="line"/> shows the error icon of a refusal or failure beside it.</summary>
    public static bool HasErrorIconBeside(FrameworkElement line)
    {
        DependencyObject row = VisualTreeHelper.GetParent(line);
        return Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(row))
            .Select(index => VisualTreeHelper.GetChild(row, index))
            .OfType<Wpf.Ui.Controls.SymbolIcon>()
            .Any(icon => icon.IsVisible && icon.Symbol == Wpf.Ui.Controls.SymbolRegular.ErrorCircle24);
    }

    /// <summary>Lets bindings, layout and rendering of everything queued so far finish.</summary>
    public static async Task SettleAsync(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        window.UpdateLayout();
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
    }

    /// <summary>Shows <paramref name="window"/> off screen, as every window test does.</summary>
    public static void ShowOffScreen(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -3000;
        window.Top = -3000;
        window.ShowActivated = false;
        window.Show();
    }
}

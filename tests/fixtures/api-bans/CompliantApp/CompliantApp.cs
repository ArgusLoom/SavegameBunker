// Compliant control (App profile): only a WPF control type, no banned call.
namespace Fixture;

internal static class CompliantApp
{
    internal static System.Windows.Controls.Button Run() => new();
}

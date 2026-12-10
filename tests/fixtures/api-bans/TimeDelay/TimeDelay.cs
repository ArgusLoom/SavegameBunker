// Category: delay without a TimeProvider. Expected violation: line 9, Task.Delay.
namespace Fixture;

internal static class TimeDelay
{
    internal static Task Run()
    {
        // The next line is the one the ban must flag.
        return Task.Delay(TimeSpan.FromSeconds(1));
    }
}

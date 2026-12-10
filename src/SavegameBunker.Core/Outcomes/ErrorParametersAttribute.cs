namespace SavegameBunker.Core.Outcomes;

/// <summary>
/// Declares, on an <see cref="ErrorCode"/> member, the names of the arguments its message is
/// formatted with, in the order <see cref="OperationError.Arguments"/> carries them.
/// </summary>
/// <remarks>
/// The names are documentation that a test can read: App's <c>Strings.resx</c> must hold exactly one
/// <c>Error_&lt;Code&gt;</c> text per member whose format items are <c>{0}</c>..<c>{n-1}</c> for the
/// <c>n</c> names declared here (CONT-04). Adding an argument to a code therefore fails the build's
/// tests until the text is updated, instead of showing a wrong or half-filled message at run time.
/// </remarks>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public sealed class ErrorParametersAttribute : Attribute
{
    /// <summary>Declares the argument names of one error code; none for a code without arguments.</summary>
    public ErrorParametersAttribute(params string[] names)
    {
        ArgumentNullException.ThrowIfNull(names);
        Names = [.. names];
    }

    /// <summary>The argument names, in the order the message formats them.</summary>
    public IReadOnlyList<string> Names { get; }
}

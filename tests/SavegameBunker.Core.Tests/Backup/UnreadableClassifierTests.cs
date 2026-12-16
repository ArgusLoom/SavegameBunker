using SavegameBunker.Core.Backup;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// <see cref="UnreadableClassifier"/> keeps "locked", "access denied" and "cloud offline" apart, so
/// the user is told what to do about each (BAK-12). The cloud code is assumption A3 of phase 4: only
/// 0x8007016A is known until an offline OneDrive machine confirms the others.
/// </summary>
public sealed class UnreadableClassifierTests
{
    [Fact]
    [Trait("Behavior", "BHV-BACKUP-221")]
    public void An_access_denied_exception_is_AccessDenied()
    {
        Assert.Equal(UnreadableReason.AccessDenied, UnreadableClassifier.Classify(new UnauthorizedAccessException()));
    }

    [Theory]
    [Trait("Behavior", "BHV-BACKUP-221")]
    [InlineData(0x80070020)]
    [InlineData(0x80070021)]
    public void A_sharing_or_lock_violation_is_SharingViolation_and_a_transient_lock(uint hresult)
    {
        IOException exception = new("locked", unchecked((int)hresult));

        Assert.Equal(UnreadableReason.SharingViolation, UnreadableClassifier.Classify(exception));
        Assert.True(UnreadableClassifier.IsTransientLock(exception));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-221")]
    public void An_offline_cloud_file_is_CloudUnavailable_and_not_a_transient_lock()
    {
        IOException exception = new("offline", unchecked((int)0x8007016A));

        Assert.Equal(UnreadableReason.CloudUnavailable, UnreadableClassifier.Classify(exception));
        Assert.False(UnreadableClassifier.IsTransientLock(exception));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-221")]
    public void Everything_else_is_Other_and_never_a_transient_lock()
    {
        Exception[] others =
        [
            new FileNotFoundException("gone"),
            new IOException("other", unchecked((int)0x80070001)),
            new InvalidDataException("not an io failure"),
        ];

        foreach (Exception other in others)
        {
            Assert.Equal(UnreadableReason.Other, UnreadableClassifier.Classify(other));
            Assert.False(UnreadableClassifier.IsTransientLock(other));
        }
    }
}

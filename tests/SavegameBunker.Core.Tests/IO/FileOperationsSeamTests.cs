using System.Reflection;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Core.Tests.IO;

/// <summary>
/// CONT-08: the interface and the fault wrapper stay in step. The member list comes from reflection,
/// so a member added to <see cref="IFileOperations"/> without a marker, or one the wrapper forwards
/// without counting, fails here instead of silently shifting every crash-test index (T-02-24).
/// </summary>
public sealed class FileOperationsSeamTests
{
    private static readonly MethodInfo[] Members = [.. typeof(IFileOperations).GetMethods()];

    private static IEnumerable<MethodInfo> Mutating() =>
        Members.Where(member => member.IsDefined(typeof(MutatingAttribute), inherit: false));

    [Fact]
    public void Every_member_carries_exactly_one_of_the_two_markers()
    {
        string[] unmarked =
        [
            .. Members
                .Where(member => member.IsDefined(typeof(MutatingAttribute), false) == member.IsDefined(typeof(NonMutatingAttribute), false))
                .Select(member => member.Name),
        ];

        Assert.True(unmarked.Length == 0, "Not marked exactly once: " + string.Join(", ", unmarked));
    }

    [Fact]
    public void The_interface_has_thirteen_members_and_OpenSharedRead_is_the_only_uncounted_one()
    {
        Assert.Equal(13, Members.Length);
        string[] uncounted = [.. Members.Where(member => member.IsDefined(typeof(NonMutatingAttribute), false)).Select(member => member.Name)];
        Assert.Equal(["OpenSharedReadAsync"], uncounted);
    }

    [Fact]
    public void Every_member_is_asynchronous_and_takes_the_cancellation_token_last()
    {
        foreach (MethodInfo member in Members)
        {
            Assert.True(
                member.ReturnType == typeof(Task) || (member.ReturnType.IsGenericType && member.ReturnType.GetGenericTypeDefinition() == typeof(ValueTask<>)),
                member.Name + " is not asynchronous");
            Assert.Equal(typeof(CancellationToken), member.GetParameters()[^1].ParameterType);
        }
    }

    public static TheoryData<string> MutatingMemberNames
    {
        get
        {
            TheoryData<string> data = [];
            foreach (MethodInfo member in Mutating())
            {
                data.Add(member.Name);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(MutatingMemberNames))]
    public async Task The_wrapper_counts_each_mutating_member_exactly_once_and_forwards_it_exactly_once(string memberName)
    {
        RecordingFileOperations inner = new();
        FaultInjectingFileOperations wrapper = new(inner, FaultPlan.None);
        MethodInfo member = typeof(IFileOperations).GetMethod(memberName)!;

        await (Task)member.Invoke(wrapper, [.. member.GetParameters().Select(Argument)])!;

        Assert.Equal(1, wrapper.MutatingCalls);
        Assert.Equal([memberName], inner.Forwarded);
        Assert.Equal([1], wrapper.CallLog.Select(entry => entry.Index));
        Assert.Equal([memberName], wrapper.CallLog.Select(entry => entry.Member));
    }

    [Fact]
    public async Task The_wrapper_forwards_the_uncounted_member_without_taking_an_index()
    {
        RecordingFileOperations inner = new();
        FaultInjectingFileOperations wrapper = new(inner, FaultPlan.None);

        await using Stream stream = await wrapper.OpenSharedReadAsync("any", CancellationToken.None);

        Assert.Equal(0, wrapper.MutatingCalls);
        Assert.Empty(wrapper.CallLog);
        Assert.Equal(["OpenSharedReadAsync"], inner.Forwarded);
    }

    private static object? Argument(ParameterInfo parameter)
    {
        Type type = parameter.ParameterType;
        if (type == typeof(string))
        {
            return "path";
        }

        if (type == typeof(CancellationToken))
        {
            return CancellationToken.None;
        }

        if (type == typeof(ReadOnlyMemory<byte>))
        {
            return ReadOnlyMemory<byte>.Empty;
        }

        if (type == typeof(ArchivePayload))
        {
            return new ArchivePayload([], [], DateTime.UnixEpoch, (_, _) => ReadOnlyMemory<byte>.Empty);
        }

        if (type == typeof(ExtractionPlan))
        {
            return new ExtractionPlan([], []);
        }

        if (type == typeof(IProgress<long>))
        {
            return null;
        }

        throw new InvalidOperationException($"The seam test cannot build an argument of type {type} for {parameter.Member.Name}; add it to Argument.");
    }

    /// <summary>An inner implementation that touches nothing and records which member the wrapper forwarded.</summary>
    private sealed class RecordingFileOperations : IFileOperations
    {
        private readonly List<string> _forwarded = [];

        public IReadOnlyList<string> Forwarded => _forwarded;

        public Task CreateDirectoryAsync(string path, CancellationToken cancellationToken) => Record(nameof(CreateDirectoryAsync));

        public Task WriteNewAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken) => Record(nameof(WriteNewAsync));

        public Task WriteDurableAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken) => Record(nameof(WriteDurableAsync));

        public Task ReplaceFileAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) => Record(nameof(ReplaceFileAsync));

        public Task PublishNewAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) => Record(nameof(PublishNewAsync));

        public Task MoveDirectoryAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) => Record(nameof(MoveDirectoryAsync));

        public Task DeleteFileAsync(string path, CancellationToken cancellationToken) => Record(nameof(DeleteFileAsync));

        public Task DeleteDirectoryAsync(string path, CancellationToken cancellationToken) => Record(nameof(DeleteDirectoryAsync));

        public Task CreateArchiveAsync(string stagingPath, ArchivePayload payload, IProgress<long>? progress, CancellationToken cancellationToken) => Record(nameof(CreateArchiveAsync));

        public Task ExtractArchiveAsync(string archivePath, string destinationDirectory, ExtractionPlan plan, IProgress<long>? progress, CancellationToken cancellationToken) => Record(nameof(ExtractArchiveAsync));

        public Task CopyNewAsync(string sourcePath, string targetPath, IProgress<long>? progress, CancellationToken cancellationToken) => Record(nameof(CopyNewAsync));

        public Task AppendLineAsync(string path, string line, CancellationToken cancellationToken) => Record(nameof(AppendLineAsync));

        public ValueTask<Stream> OpenSharedReadAsync(string path, CancellationToken cancellationToken)
        {
            _forwarded.Add(nameof(OpenSharedReadAsync));
            return new ValueTask<Stream>(new MemoryStream());
        }

        private Task Record(string member)
        {
            _forwarded.Add(member);
            return Task.CompletedTask;
        }
    }
}

using System.IO;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Acceptance.World;
using SavegameBunker.Models;
using SavegameBunker.Services;

namespace SavegameBunker.Acceptance.V1;

// Restore slice: v1's RestoreService with every question it asks recorded.
public sealed partial class V1Driver
{
    private const string RestoreServiceSource = "src/SavegameBunker/Services/RestoreService.cs";

    private static readonly Lazy<MessageRule<RestoreFailureCode>[]> RestoreRuleTable = new(BuildRestoreRules);

    /// <summary>
    /// Every failure text <c>RestoreService.Restore</c> produces at v1.0.2, with the code it means. v1
    /// reports why a restore failed as prose only, so this table is how the driver learns the code; unfamiliar
    /// text throws <see cref="UnmappedV1MessageException"/> instead of being guessed at. The patterns are
    /// disjoint: the extraction rule excludes the two swap texts, and the safety-backup rule is the backup
    /// failure table without its path rule (a restore reports its own path failure first). The authored
    /// sentences are read from <c>Strings</c>, so a reworded v1 text cannot leave a stale pattern behind.
    /// A <c>subject</c> group is what the message names, a <c>detail</c> group the cause it gives, a
    /// <c>skipped</c> group the paths a safety backup could not read.
    /// </summary>
    private static IReadOnlyList<MessageRule<RestoreFailureCode>> RestoreRules => RestoreRuleTable.Value;

    /// <summary>
    /// Restores with v1's <see cref="RestoreService"/>. The question the user is asked is recorded with its
    /// answer, so a declined restore is the only way to <see cref="OutcomeKind.Declined"/>: it is derived from a
    /// recorded "no", never from a result that merely changed nothing. v1's restore cannot be cancelled while it
    /// runs, so <paramref name="ct"/> is not observed. An exception thrown by <paramref name="confirm"/> is the
    /// test's own failure: it answers "no" so nothing is replaced, and is rethrown once v1 has returned.
    /// </summary>
    public async Task<RestoreOutcome> RestoreAsync(
        string catalogPath,
        string gameId,
        string archivePath,
        Func<PromptInfo, bool> confirm,
        IProgress<int>? progress = null,
        CancellationToken ct = default)
    {
        var context = await LoadGameAsync(catalogPath, gameId);
        var backupRoot = context.BackupRoot
            ?? throw new InvalidOperationException(
                $"The catalog '{catalogPath}' has no usable backup folder ({context.BackupRootError}); a restore test needs one.");
        var gameArchiveDir = Path.Combine(backupRoot, context.Game.Id);

        var prompts = new List<PromptRecord>();
        Exception? thrownByConfirm = null;

        bool Ask(RestorePrompt prompt)
        {
            var info = new PromptInfo(prompt.SaveDir, prompt.SafetyBackupPath, ArchiveInspector.ArchivesIn(gameArchiveDir));
            bool answer;
            try
            {
                answer = confirm(info);
            }
            catch (Exception ex)
            {
                thrownByConfirm ??= ex;
                answer = false;
            }

            prompts.Add(new PromptRecord(info, answer));
            return answer;
        }

        var result = await Task.Run(() => _restore.Restore(context.Game, backupRoot, archivePath, Ask, progress));
        if (thrownByConfirm is not null)
        {
            ExceptionDispatchInfo.Capture(thrownByConfirm).Throw();
        }

        // The safety archive is known only from the question; it counts when it is still on disk, so a
        // declined restore (v1 deletes it again) names none and a restore that failed later still names it.
        var safetyPath = prompts.Count > 0 && prompts[^1].Info.SafetyArchivePath is { } path && File.Exists(path) ? path : null;
        ArchiveNameKind? safetyKind = safetyPath is null ? null : NameKindOf(safetyPath);

        if (result.Cancelled)
        {
            var declined = prompts.Any(prompt => !prompt.Answer);
            return new RestoreOutcome(declined ? OutcomeKind.Declined : OutcomeKind.Cancelled, safetyPath, safetyKind, null, prompts, []);
        }

        if (result.Success)
        {
            return new RestoreOutcome(OutcomeKind.Restored, safetyPath, safetyKind, null, prompts, []);
        }

        var code = V1MessageMap.Map(RestoreRules, result.Message);
        var skipped = code == RestoreFailureCode.SafetyBackupIncomplete
            ? SplitNamedList(RestoreGroup(result.Message, "skipped"))
            : [];
        var subject = RestoreGroup(result.Message, "subject");
        var detail = RestoreGroup(result.Message, "detail");
        return new RestoreOutcome(
            OutcomeKind.Failed,
            safetyPath,
            safetyKind,
            code,
            prompts,
            [.. skipped.Select(skippedPath => new RestoreWarning(RestoreWarningKind.SkippedPath, skippedPath))],
            subject.Length > 0 ? subject : null,
            detail.Length > 0 ? detail : null);
    }

    private static MessageRule<RestoreFailureCode>[] BuildRestoreRules()
    {
        // A failed safety backup returns the backup's own failure text, so the safety rule is that table.
        var backupTexts = string.Join(
            "|",
            BackupRules
                .Where(rule => rule.Code != BackupFailureCode.PathUnresolvable)
                .Select(rule => "(?:" + rule.Pattern + ")"));

        const string swapPhrases = "(?:the save folder is in use|the restored folder could not be put in place)";

        return
        [
            new(RestoreFailureCode.PathUnresolvable, Exact: null,
                Pattern: "Save folder for (?<subject>.*?): (?<detail>.*)",
                Source: RestoreServiceSource + "#L68@v1.0.2"),
            new(RestoreFailureCode.LayoutOverlap, Exact: null,
                Pattern: Sentence("str_restore_backupFolderInsideSaveFolder", "(?<subject>.*)"),
                Source: StringsSource + " str_restore_backupFolderInsideSaveFolder, used at " + RestoreServiceSource + "#L293@v1.0.2"),
            new(RestoreFailureCode.LayoutOverlap, Exact: null,
                Pattern: Sentence("str_restore_saveFolderHoldsOtherBackups", "(?<subject>.*)"),
                Source: StringsSource + " str_restore_saveFolderHoldsOtherBackups, used at " + RestoreServiceSource + "#L301@v1.0.2"),
            new(RestoreFailureCode.ArchiveNotInBackupFolder, Exact: null,
                Pattern: "Archive is not a backup of (?<subject>.*?) in the configured backup folder: (?<detail>.*)",
                Source: RestoreServiceSource + "#L88-L89@v1.0.2"),
            new(RestoreFailureCode.ArchiveTooLarge, Exact: null,
                Pattern: Sentence("str_restore_archiveTooLarge", "(?<subject>.*)"),
                Source: StringsSource + " str_restore_archiveTooLarge, used at " + RestoreServiceSource + "#L92@v1.0.2"),
            new(RestoreFailureCode.SafetyBackupIncomplete, Exact: null,
                Pattern: Sentence("str_restore_safetyBackupIncomplete", "(?<subject>.*?)", "(?<skipped>.*)"),
                Source: StringsSource + " str_restore_safetyBackupIncomplete, used at " + RestoreServiceSource + "#L121@v1.0.2"),
            new(RestoreFailureCode.VerificationFailed, Exact: null,
                Pattern: "Restore verification failed for (?<subject>.*?): (?<detail>.*)\\.",
                Source: RestoreServiceSource + "#L165@v1.0.2"),
            new(RestoreFailureCode.SwapFailed, Exact: null,
                Pattern: "Restore failed for (?<subject>.*?): " + swapPhrases + " \\((?<detail>.*)\\)\\.",
                Source: RestoreServiceSource + "#L188@v1.0.2 and #L225@v1.0.2"),
            new(RestoreFailureCode.ArchiveUnreadable, Exact: null,
                Pattern: "Restore failed for (?<subject>.*?): (?!" + swapPhrases + " \\()(?<detail>.*)",
                Source: RestoreServiceSource + "#L149@v1.0.2 and #L238@v1.0.2"),
            new(RestoreFailureCode.SafetyBackupFailed, Exact: null,
                Pattern: backupTexts,
                Source: "the failure table of V1Driver.Backup.cs, returned by " + RestoreServiceSource + "#L107-L109@v1.0.2"),
        ];
    }

    /// <summary>
    /// The pattern for an authored sentence with its <c>{n}</c> holes replaced by the given regular
    /// expressions, built from the text itself so the wording is never copied.
    /// </summary>
    private static string Sentence(string key, params string[] holes)
    {
        var tokens = holes.Select((_, index) => $"\u0001{index}\u0002").ToArray();
        var pattern = Regex.Escape(Strings.Format(key, [.. tokens]));
        for (var index = 0; index < holes.Length; index++)
        {
            pattern = pattern.Replace(tokens[index], holes[index], StringComparison.Ordinal);
        }

        return pattern;
    }

    /// <summary>The named group of the first <see cref="RestoreRules"/> pattern that matches <paramref name="message"/>, or empty.</summary>
    private static string RestoreGroup(string message, string group)
    {
        foreach (var rule in RestoreRules)
        {
            if (rule.Pattern is null)
            {
                continue;
            }

            var match = Regex.Match(
                message,
                @"\A(?:" + rule.Pattern + @")\z",
                RegexOptions.CultureInvariant | RegexOptions.Singleline);
            if (match.Success && match.Groups[group].Success)
            {
                return match.Groups[group].Value;
            }
        }

        return "";
    }
}

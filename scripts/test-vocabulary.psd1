@{
    # Closed skip-reason vocabulary (Phase 1 CONVENTIONS section 4). A skipped test's reason must start
    # with one of these prefixes followed by a colon.
    SkipPrefixes = @('pending', 'decision', 'platform')

    # The capabilities a 'platform: <capability> <detail>' skip may name: the probes of
    # tests/SavegameBunker.Acceptance/Layouts/Capabilities.cs, plus the known folders a machine may relocate.
    # 'windows-paths' marks Windows path syntax (drive letters, UNC shares, reserved names) that only a
    # Windows host can judge: Linux path semantics are no oracle for it (R1, phase 2 research).
    # 'case-sensitive-fs' and 'refused-file-name' are the Core walker's own host checks (BHV-BACKUP-228/229):
    # only a case-sensitive file system that accepts any name can build those layouts, so NTFS skips them.
    PlatformCapabilities = @('symlink', 'junction', 'deny-acl', 'file-lock', 'cloud-placeholder', 'known-folder', 'windows-paths', 'case-sensitive-fs', 'refused-file-name')

    # UD-1: the one place the accepted decision IDs live. Scripts read this key with
    # Import-PowerShellDataFile and never repeat the list.
    AcceptedDecisionIds = @('OD1', 'OD8', 'OD12', 'OD13', 'OD15', 'OD17', 'OD20')

    # Flipped to $true by the Phase 1 exit-gate plan (01-21). scripts/lint-wiki.ps1 -ExitGate auto reads it:
    # while it is $false the deferred schema rules (missing tests, unknown trait IDs, missing @v1.0.2 files,
    # pending class sections, uncovered features) are warnings; once it is $true they are errors.
    ExitGatePassed = $true
}

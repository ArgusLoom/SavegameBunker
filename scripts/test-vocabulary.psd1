@{
    # Closed skip-reason vocabulary (Phase 1 CONVENTIONS section 4). A skipped test's reason must start
    # with one of these prefixes followed by a colon.
    SkipPrefixes = @('pending', 'decision', 'platform')

    # UD-1: the one place the accepted decision IDs live. Scripts read this key with
    # Import-PowerShellDataFile and never repeat the list.
    AcceptedDecisionIds = @('OD1', 'OD8', 'OD12', 'OD13', 'OD15', 'OD17', 'OD20')
}

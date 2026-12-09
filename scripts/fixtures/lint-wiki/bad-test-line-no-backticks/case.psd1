@{
    # WR-01: a Test line that is plain text (no backticked Class.Method) is an error, even though it is non-empty.
    ExpectedExitCode = 1
    ExpectedOutput   = 'Test line names no backticked Class.Method'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests'; V1InventoryFile = 'v1-keys.txt' }
    LiteralArguments = @{ ExitGate = 'on' }
}

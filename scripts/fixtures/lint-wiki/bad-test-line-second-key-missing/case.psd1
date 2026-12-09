@{
    # WR-01: every backticked Class.Method on a Test line is checked, not only the first one.
    ExpectedExitCode = 1
    ExpectedOutput   = "names test 'PathsContract.Missing_second'"
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests'; V1InventoryFile = 'v1-keys.txt' }
    LiteralArguments = @{ ExitGate = 'on' }
}

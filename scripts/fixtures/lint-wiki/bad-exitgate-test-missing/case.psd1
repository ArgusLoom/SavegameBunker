@{
    # With -ExitGate on, a Test line naming a missing test is an error.
    ExpectedExitCode = 1
    ExpectedOutput   = 'which was not found under'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests'; V1InventoryFile = 'v1-keys.txt' }
    LiteralArguments = @{ ExitGate = 'on' }
}

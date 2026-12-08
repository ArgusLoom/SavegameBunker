@{
    # With -ExitGate on, a pending class section is an error even without a gap.
    ExpectedExitCode = 1
    ExpectedOutput   = 'is still Status: pending after the exit gate'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests'; V1InventoryFile = 'v1-keys.txt' }
    LiteralArguments = @{ ExitGate = 'on' }
}

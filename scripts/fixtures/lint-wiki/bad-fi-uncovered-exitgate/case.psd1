@{
    # With -ExitGate on, an active FI ID that no UI script item covers is an error.
    ExpectedExitCode = 1
    ExpectedOutput   = 'active feature FI-002 is not covered by any UI acceptance script item'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests'; V1InventoryFile = 'v1-keys.txt' }
    LiteralArguments = @{ ExitGate = 'on' }
}

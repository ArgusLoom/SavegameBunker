@{
    # A pending section with a gap, a missing Test line and a correct Class.* row: warnings only.
    ExpectedExitCode = 0
    ExpectedOutput   = '(Status: pending)'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests'; V1InventoryFile = 'v1-keys.txt' }
    # Pinned off: these cases test the pre-gate rules, and ExitGatePassed in test-vocabulary.psd1 is now true.
    LiteralArguments = @{ ExitGate = 'off' }
}

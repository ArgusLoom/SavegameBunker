@{
    # WR-02 (iteration 2): a contract test with Trait attributes before Fact in one combined list and both
    # traits passes, with the deferred rules on. A helper whose trait VALUE is the word "Fact" is not a test.
    ExpectedExitCode = 0
    ExpectedOutput   = 'Wiki lint: 0 error(s)'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests'; V1InventoryFile = 'v1-keys.txt' }
    LiteralArguments = @{ ExitGate = 'on' }
}

@{
    # WR-02: a single-line "[Fact] [Trait ...] public void X() { }" contract test with both traits passes, with
    # the deferred rules on. The same layout across two lines is the baseline other fixtures already cover.
    ExpectedExitCode = 0
    ExpectedOutput   = 'Wiki lint: 0 error(s)'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests'; V1InventoryFile = 'v1-keys.txt' }
    LiteralArguments = @{ ExitGate = 'on' }
}

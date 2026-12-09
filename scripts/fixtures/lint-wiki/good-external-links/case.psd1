@{
    # WR-17 guard: real URL schemes and in-page anchors are still not treated as repository paths.
    ExpectedExitCode = 0
    ExpectedOutput   = 'Wiki lint: 0 error(s)'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
    LiteralArguments = @{ ExitGate = 'off' }
}

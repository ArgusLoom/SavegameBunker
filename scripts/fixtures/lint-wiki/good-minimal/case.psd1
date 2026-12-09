@{
    # A wiki with an index, a log and one linked page: no findings.
    ExpectedExitCode = 0
    ExpectedOutput   = 'Wiki lint: 0 error(s)'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
    # Pinned off: these cases test the pre-gate rules, and ExitGatePassed in test-vocabulary.psd1 is now true.
    LiteralArguments = @{ ExitGate = 'off' }
}

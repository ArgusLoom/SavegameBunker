@{
    # A last_verified date well after today is flagged, as a warning: the exit code stays 0.
    ExpectedExitCode = 0
    ExpectedOutput   = 'is in the future'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
    LiteralArguments = @{ ExitGate = 'off' }
}

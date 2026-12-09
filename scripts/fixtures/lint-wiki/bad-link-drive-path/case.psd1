@{
    # WR-17: a Windows drive path is not a URL scheme; it leaves the repository.
    ExpectedExitCode = 1
    ExpectedOutput   = 'leaves the repository'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
    LiteralArguments = @{ ExitGate = 'off' }
}

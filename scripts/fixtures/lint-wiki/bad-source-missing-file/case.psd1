@{
    # WR-16: a repository-document source whose file does not exist is an error, not just a prefix match.
    ExpectedExitCode = 1
    ExpectedOutput   = 'names a file that does not exist'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
    LiteralArguments = @{ ExitGate = 'off' }
}

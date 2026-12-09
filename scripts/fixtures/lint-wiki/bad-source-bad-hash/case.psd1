@{
    # WR-16: a word built from a-f letters is not a commit; the hash form is verified with git cat-file.
    ExpectedExitCode = 1
    ExpectedOutput   = 'names no commit in this repository'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
    LiteralArguments = @{ ExitGate = 'off' }
}

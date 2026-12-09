@{
    # WR-16: every accepted source form that points at something real passes: a repository document with an
    # anchor, a docs/ file, a path@tag citation, and a commit (the v1.0.2 release commit, 2eebb47).
    ExpectedExitCode = 0
    ExpectedOutput   = 'Wiki lint: 0 error(s)'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
    LiteralArguments = @{ ExitGate = 'off' }
}

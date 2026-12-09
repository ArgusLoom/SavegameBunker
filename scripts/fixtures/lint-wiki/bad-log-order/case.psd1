@{
    # log.md with an older date above a newer one is an error.
    ExpectedExitCode = 1
    ExpectedOutput   = 'log entries must be newest first'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

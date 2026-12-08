@{
    # A status outside draft|stable|deprecated is an error.
    ExpectedExitCode = 1
    ExpectedOutput   = 'status ''wip'' is not one of: draft, stable, deprecated'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

@{
    # A Decision trait with an empty value is an error.
    ExpectedExitCode = 1
    ExpectedOutput   = 'Decision trait has an empty value'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

@{
    # A behavior page with an empty sources list is an error.
    ExpectedExitCode = 1
    ExpectedOutput   = 'requires a non-empty sources list'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

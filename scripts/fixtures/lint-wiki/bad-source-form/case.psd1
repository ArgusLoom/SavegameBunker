@{
    # A sources entry matching no accepted form is an error.
    ExpectedExitCode = 1
    ExpectedOutput   = 'matches no accepted form'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

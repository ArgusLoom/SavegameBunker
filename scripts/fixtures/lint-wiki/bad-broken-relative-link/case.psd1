@{
    # A relative link to a missing file is an error.
    ExpectedExitCode = 1
    ExpectedOutput   = 'broken relative link'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

@{
    # The same BHV ID defined twice is an error.
    ExpectedExitCode = 1
    ExpectedOutput   = 'duplicate behaviour ID BHV-PATHS-001'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

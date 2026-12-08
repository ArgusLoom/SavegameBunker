@{
    # A Contracts test with a Slice but no Behavior trait is an error.
    ExpectedExitCode = 1
    ExpectedOutput   = 'needs both a Behavior and a Slice trait'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

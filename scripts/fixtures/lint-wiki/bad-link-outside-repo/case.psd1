@{
    # A relative link that leaves the repository is an error (T-01-10).
    ExpectedExitCode = 1
    ExpectedOutput   = 'leaves the repository'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

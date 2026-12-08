@{
    # status deprecated needs superseded_by.
    ExpectedExitCode = 1
    ExpectedOutput   = 'deprecated but has no superseded_by'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

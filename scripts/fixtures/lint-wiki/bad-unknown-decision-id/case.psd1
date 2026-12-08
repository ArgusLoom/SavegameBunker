@{
    # A Decision trait outside AcceptedDecisionIds is an error.
    ExpectedExitCode = 1
    ExpectedOutput   = '''OD99'' is not an accepted decision ID'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

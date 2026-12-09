@{
    # Zero results must never read as a pass.
    ExpectedExitCode = 1
    ExpectedOutput   = 'no test results found'
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = '../../../skip-allowance.json' }
}

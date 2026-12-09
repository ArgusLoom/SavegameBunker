@{
    # A decision: skip with no ID list is malformed.
    ExpectedExitCode = 1
    ExpectedOutput   = 'decision reason must be'
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = '../../../skip-allowance.json' }
}

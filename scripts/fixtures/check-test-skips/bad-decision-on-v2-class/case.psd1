@{
    # A decision: skip is legal only on a class whose name ends _V1.
    ExpectedExitCode = 1
    ExpectedOutput   = 'only in a class ending _V1'
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = '../../../skip-allowance.json' }
}

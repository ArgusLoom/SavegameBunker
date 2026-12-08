@{
    # OD99 is outside AcceptedDecisionIds in test-vocabulary.psd1.
    ExpectedExitCode = 1
    ExpectedOutput   = 'OD99'
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = '../../../skip-allowance.json' }
}

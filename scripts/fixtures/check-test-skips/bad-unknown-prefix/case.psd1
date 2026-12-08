@{
    # The skip reason "flaky on CI" is outside the closed vocabulary: the gate must exit 1.
    ExpectedExitCode = 1
    ExpectedOutput   = 'flaky on CI'
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = '../../../skip-allowance.json' }
}

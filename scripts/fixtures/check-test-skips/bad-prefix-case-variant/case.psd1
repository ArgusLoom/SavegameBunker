@{
    # Prefix matching is ordinal and case-sensitive, so Platform: is outside the vocabulary.
    ExpectedExitCode = 1
    ExpectedOutput   = 'Platform: x'
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = '../../../skip-allowance.json' }
}

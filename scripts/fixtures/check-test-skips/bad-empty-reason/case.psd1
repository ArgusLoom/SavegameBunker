@{
    # A skip with an empty message is an unknown prefix.
    ExpectedExitCode = 1
    ExpectedOutput   = "has reason ''"
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = '../../../skip-allowance.json' }
}

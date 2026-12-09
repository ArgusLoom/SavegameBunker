@{
    # A skip with an empty message is an unknown prefix.
    ExpectedExitCode = 1
    ExpectedOutput   = "skip reason '' must start with"
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = '../../../skip-allowance.json' }
}

@{
    # Results exist, but none comes from a class ending _V2; with a minimum of 1 the gate must fail.
    ExpectedExitCode = 1
    ExpectedOutput   = 'only 0 result(s) from classes ending _V2, expected at least 1'
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = '../../../skip-allowance.json' }
    LiteralArguments = @{ MinV2Results = '1' }
}

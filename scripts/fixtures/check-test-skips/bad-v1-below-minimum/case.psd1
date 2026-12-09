@{
    # WR-04: results exist, but none comes from a class ending _V1; with a minimum of 1 the gate must fail.
    ExpectedExitCode = 1
    ExpectedOutput   = 'only 0 result(s) from classes ending _V1, expected at least 1'
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = '../../../skip-allowance.json' }
    LiteralArguments = @{ MinV1Results = '1' }
}

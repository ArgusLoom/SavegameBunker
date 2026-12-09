@{
    # WR-04: one result from a _V1 class satisfies a minimum of 1.
    ExpectedExitCode = 0
    ExpectedOutput   = 'Skip gate: 1 result(s), 1 passed, 0 skipped, 0 failed.'
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = '../../../skip-allowance.json' }
    LiteralArguments = @{ MinV1Results = '1' }
}

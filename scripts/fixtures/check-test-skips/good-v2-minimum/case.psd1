@{
    # Control: a passed and a pending result on a _V2 class satisfy a minimum of 1 and the pending rule.
    ExpectedExitCode = 0
    ExpectedOutput   = 'Skip gate: 2 result(s), 1 passed, 1 skipped, 0 failed.'
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = 'allowance.json' }
    LiteralArguments = @{ MinV2Results = '1' }
}

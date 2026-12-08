@{
    # Any Failed result fails the gate.
    ExpectedExitCode = 1
    ExpectedOutput   = "outcome 'Failed'"
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = '../../../skip-allowance.json' }
}

@{
    # One passed result and one skip with an accepted "platform:" reason.
    ExpectedExitCode = 0
    ExpectedOutput   = 'Skip gate: 2 result(s), 1 passed, 1 skipped, 0 failed.'
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = '../../../skip-allowance.json' }
}

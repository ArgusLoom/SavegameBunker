@{
    # A pending: skip whose slice is in pendingAllowedSlices is allowed.
    ExpectedExitCode = 0
    ExpectedOutput   = 'Skip gate: 2 result(s), 1 passed, 1 skipped, 0 failed.'
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = 'allowance.json' }
}

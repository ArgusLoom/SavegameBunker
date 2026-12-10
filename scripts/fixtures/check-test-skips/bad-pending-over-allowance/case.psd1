@{
    # A pending: skip whose slice is not in the allowance fails the gate (this fixture's allowance is empty).
    ExpectedExitCode = 1
    ExpectedOutput   = "slice 'Backup' is not in pendingAllowedSlices"
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = 'allowance.json' }
}

@{
    # The committed allowance is empty, so any pending: skip fails the gate.
    ExpectedExitCode = 1
    ExpectedOutput   = "slice 'Backup' is not in pendingAllowedSlices"
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = '../../../skip-allowance.json' }
}

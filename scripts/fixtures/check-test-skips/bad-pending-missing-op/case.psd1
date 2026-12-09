@{
    # A pending reason without 'op=<Operation>' is not the documented form.
    ExpectedExitCode = 1
    ExpectedOutput   = "pending reason must read 'pending: slice=<Slice> op=<Operation>'"
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = 'allowance.json' }
}

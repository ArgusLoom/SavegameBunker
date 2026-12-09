@{
    # 'slice=' anywhere in the text used to pass; the reason must read exactly
    # 'pending: slice=<Slice> op=<Operation>'.
    ExpectedExitCode = 1
    ExpectedOutput   = "pending reason must read 'pending: slice=<Slice> op=<Operation>'"
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = 'allowance.json' }
}

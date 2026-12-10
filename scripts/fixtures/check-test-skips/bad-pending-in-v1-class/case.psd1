@{
    # A pending: skip in a class that does not end _V2 fails even when its slice is in the allowance.
    ExpectedExitCode = 1
    ExpectedOutput   = 'allowed only in a class ending _V2'
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = 'allowance.json' }
}

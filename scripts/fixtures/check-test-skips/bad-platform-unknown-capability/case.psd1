@{
    # WR-03: a platform: skip must name a capability from PlatformCapabilities.
    ExpectedExitCode = 1
    ExpectedOutput   = "capability 'because' is not in PlatformCapabilities"
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = '../../../skip-allowance.json' }
}

@{
    # WR-03: an accepted decision skip on a _V1 class is still a violation when the contract method does not
    # carry exactly those Decision traits (here OD1 only, while the skip says OD13,OD15).
    ExpectedExitCode = 1
    ExpectedOutput   = 'carries no Decision traits with exactly those IDs'
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = '../../../skip-allowance.json'; ContractsDir = 'contracts' }
}

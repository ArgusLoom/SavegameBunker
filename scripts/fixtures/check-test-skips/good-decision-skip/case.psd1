@{
    # Accepted decision IDs on a _V1 class are a legal skip when the contract method carries exactly those
    # Decision traits (the fixture lists OD15 before OD13; the reason is sorted by number).
    ExpectedExitCode = 0
    ExpectedOutput   = 'Skip gate: 2 result(s), 1 passed, 1 skipped, 0 failed.'
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = '../../../skip-allowance.json'; ContractsDir = 'contracts' }
}

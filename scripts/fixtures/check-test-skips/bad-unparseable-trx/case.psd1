@{
    # A TRX that cannot be parsed fails the gate and names the file.
    ExpectedExitCode = 1
    ExpectedOutput   = 'broken.trx'
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = '../../../skip-allowance.json' }
}

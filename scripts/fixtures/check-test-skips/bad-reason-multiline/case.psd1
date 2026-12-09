@{
    # CR/LF in a reason are collapsed before printing, so the reason stays on one log line and a
    # second '::command' cannot start a line.
    ExpectedExitCode = 1
    ExpectedOutput   = "skip reason 'nope ::error::forged' must start with"
    Arguments        = @{ ResultsDir = 'results'; AllowanceFile = 'allowance.json' }
}

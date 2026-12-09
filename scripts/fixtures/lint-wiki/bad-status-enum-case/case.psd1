@{
    # A status written in capitals is an error: the enum check is case-sensitive.
    ExpectedExitCode = 1
    ExpectedOutput   = 'status ''STABLE'' is not one of'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

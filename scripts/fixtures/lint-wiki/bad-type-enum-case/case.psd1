@{
    # A type written with a capital letter is an error: the enum check is case-sensitive.
    ExpectedExitCode = 1
    ExpectedOutput   = 'type ''Behavior'' is not one of'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

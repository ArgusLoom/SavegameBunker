@{
    # An applies_to written in capitals is an error: the enum check is case-sensitive.
    ExpectedExitCode = 1
    ExpectedOutput   = 'applies_to ''V1'' is not one of'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

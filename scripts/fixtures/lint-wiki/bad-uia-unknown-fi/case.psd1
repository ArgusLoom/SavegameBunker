@{
    # A UI script item covering an FI ID that is not in the inventory is an error.
    ExpectedExitCode = 1
    ExpectedOutput   = 'covers FI-099, which is not in the feature inventory'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

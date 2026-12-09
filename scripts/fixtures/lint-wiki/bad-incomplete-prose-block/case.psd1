@{
    # An entry with no Test line and only Given/When is an error.
    ExpectedExitCode = 1
    ExpectedOutput   = 'has neither a Test line nor a complete prose block'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

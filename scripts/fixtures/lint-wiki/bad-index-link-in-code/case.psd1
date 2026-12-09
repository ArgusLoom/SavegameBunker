@{
    # A page linked from index.md only inside a fenced block or inline code is not indexed.
    ExpectedExitCode = 1
    ExpectedOutput   = 'page is not linked from index.md'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

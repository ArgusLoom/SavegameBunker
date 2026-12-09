@{
    # WR-02 (iteration 2): the same hole through a combined attribute list, "[Trait(...), Fact]". Fact is the
    # last entry of the list, so a rule that only looks at the start of the line never sees it.
    ExpectedExitCode = 1
    ExpectedOutput   = 'needs both a Behavior and a Slice trait'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

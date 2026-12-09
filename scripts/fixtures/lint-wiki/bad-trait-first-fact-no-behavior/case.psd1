@{
    # WR-02 (iteration 2): a contract test whose Trait attribute comes before [Fact] on a single line must not
    # evade the Behavior/Slice rule; the test is recognised wherever Fact sits among the attributes.
    ExpectedExitCode = 1
    ExpectedOutput   = 'needs both a Behavior and a Slice trait'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

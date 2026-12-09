@{
    # WR-02: a single-line "[Fact] public void X() { }" contract test without traits must not evade the
    # Behavior/Slice rule just because the attribute and the declaration share a line.
    ExpectedExitCode = 1
    ExpectedOutput   = 'needs both a Behavior and a Slice trait'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

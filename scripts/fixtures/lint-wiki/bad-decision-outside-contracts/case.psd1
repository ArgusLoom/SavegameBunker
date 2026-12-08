@{
    # A Decision trait outside the Contracts folder is an error.
    ExpectedExitCode = 1
    ExpectedOutput   = 'Decision trait outside tests/SavegameBunker.Acceptance/Contracts'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

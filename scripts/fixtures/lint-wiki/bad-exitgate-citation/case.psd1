@{
    # With -ExitGate on, a @v1.0.2 citation to a file absent at the tag is an error.
    ExpectedExitCode = 1
    ExpectedOutput   = 'src/DoesNotExist.cs@v1.0.2'' names a file that does not exist at tag v1.0.2'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests'; V1InventoryFile = 'v1-keys.txt' }
    LiteralArguments = @{ ExitGate = 'on' }
}

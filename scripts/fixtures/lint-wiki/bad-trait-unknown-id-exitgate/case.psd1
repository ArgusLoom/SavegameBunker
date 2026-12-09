@{
    # With -ExitGate on, a Behavior trait naming an undefined ID is an error (a warning with the gate off).
    ExpectedExitCode = 1
    ExpectedOutput   = 'Behavior trait BHV-PATHS-999 is not defined in the wiki'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests'; V1InventoryFile = 'v1-keys.txt' }
    LiteralArguments = @{ ExitGate = 'on' }
}

@{
    # A key in a Ported from line and in an unmapped row is a double claim.
    ExpectedExitCode = 1
    ExpectedOutput   = 'double claim'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests'; V1InventoryFile = 'v1-keys.txt' }
}

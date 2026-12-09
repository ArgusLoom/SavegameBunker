@{
    # A Class.* row whose Count differs from the inventory is an error.
    ExpectedExitCode = 1
    ExpectedOutput   = 'counts 3 methods but FooTests has 2'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests'; V1InventoryFile = 'v1-keys.txt' }
}

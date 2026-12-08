@{
    # An ingested class section with a key neither ported nor listed is an error.
    ExpectedExitCode = 1
    ExpectedOutput   = '''FooTests.B'' is neither ported nor listed'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests'; V1InventoryFile = 'v1-keys.txt' }
}

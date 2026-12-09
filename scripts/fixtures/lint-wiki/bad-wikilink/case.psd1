@{
    # A [[wikilink]] outside code is an error.
    ExpectedExitCode = 1
    ExpectedOutput   = '[[wikilink]] found'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

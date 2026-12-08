@{
    # Equal log dates in any order, other op words, skipped links, a fenced wikilink and unordered index lines all pass.
    ExpectedExitCode = 0
    ExpectedOutput   = 'Wiki lint: 0 error(s)'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

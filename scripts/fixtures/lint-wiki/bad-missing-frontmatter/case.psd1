@{
    # page.md has no frontmatter block: the lint must report it and exit 1.
    ExpectedExitCode = 1
    ExpectedOutput   = 'frontmatter'
    Arguments        = @{ WikiPath = 'wiki'; TestsPath = 'tests' }
}

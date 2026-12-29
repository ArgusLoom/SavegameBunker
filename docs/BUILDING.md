# Building and releasing

You need the .NET 10 SDK. The app has two shipped NuGet packages, WPF-UI 4.3.0 and
CommunityToolkit.Mvvm 8.4.2, plus a build-only analyzer that never reaches the output. `dotnet build`
works on Windows, Linux and macOS; running the app needs Windows.

```powershell
dotnet build SavegameBunker.sln
dotnet test SavegameBunker.sln
dotnet run --project src/SavegameBunker.App
```

`dotnet test` on the whole solution needs Windows. The tests of `SavegameBunker.Core` and the acceptance
suite are portable and also run on Linux; the app tests run on Windows only.

The single-file publish command is in [Releasing](#releasing). The exe it makes runs without the SDK or a
.NET runtime.

## Releasing

Releases are built by CI ([`release.yml`](../.github/workflows/release.yml)) when a `v*` tag is
pushed. Before pushing the tag:

- make sure the test suite is green. [`test.yml`](../.github/workflows/test.yml) runs it for every push and
  pull request (and on demand from the Actions tab), and the release workflow runs it again and stops if
  it fails;
- confirm the CHANGELOG has a `## [<Version>] - YYYY-MM-DD` section (it becomes the release
  notes) and the `<Version>` in `src/SavegameBunker.App/SavegameBunker.App.csproj` matches the tag.

The workflow has these jobs:

1. `test` runs the test suite.
2. `guide` builds the user guide in English and German.
3. `package` publishes the exe, adds the guide as `help/`, `LICENSE.txt` and `THIRD-PARTY-NOTICES.txt`
   (the license and notice files of every package inside the exe), and zips it with a SHA-256 file.
4. `release` creates the GitHub release, `attest` attaches build provenance and `pages` publishes the
   guide. These three run for a tag only.

Starting the workflow by hand on a branch is a dry run: it tests, builds and packs the whole download
and publishes nothing.

The exe of a release can be rebuilt byte for byte from its tag on the same CI image with the same SDK
version; the release notes name the SDK version and the image. The help pages and the ZIP are not part of
this claim, and neither is a build on another system.

To publish the single-file exe locally, use the flags of the workflow (which also stamps the release date
with `-p:BuildDate`):

```powershell
dotnet publish src/SavegameBunker.App/SavegameBunker.App.csproj -c Release -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:EnableWindowsTargeting=true -p:DebugType=none -p:DebugSymbols=false -o publish
```

# Spike 02: final paths and the single-instance mutex

**Date:** 2026-12-10, Phase 3 Step 0.
**Question:** Which path spellings does the shipped `WindowsPathCanonicalizer` resolve to the same final
path on a real Windows machine, which fail closed, how long does a dead network share block a resolve, and
how does the `Global\SavegameBunker.<SID>` mutex behave across two processes of one user?
**Run:** `dotnet run -c Release` in this folder (Windows 11, NTFS, not elevated). Raw output:
`spike-output.txt`, with the user profile, the user name, the machine name, the volume GUID and the SID
replaced by placeholders. The project loads the shipped canonicalizer from the App assembly by
reflection, so it measures the code that ships. It is not in the solution or in CI and imports none of the
repository props.

## Verdict

The shipped canonicalizer resolves every local spelling that could be tested to one final path: junction,
`subst`, volume GUID path, trailing separator, `..` segments and a nonexistent subfolder. In each case the
overlap verdict is right on the canonical form and wrong on the raw spelling for the link-based ones. A dead
share fails closed with `null` after about 21 s, which is far over any sane time limit, so the
time-limited wrapper is needed. The mutex works across two processes of one user. Four scenarios could not
be exercised on this machine: a directory symlink, an 8.3 short name, the SMB loopback spellings and a drive
mapped to the admin share. Each is recorded below with its reason, and none changes the design.

## Observations

| # | Scenario | Result |
|---|----------|--------|
| S1 | Junction (`mklink /J`), also with an inner folder and a nonexistent leaf | Resolves to the target in 0 ms. The overlap verdict against the plain target is false on the raw spelling and true on the canonical one |
| S2 | Directory symlink (`mklink /D`) | Not run: the symlink privilege is missing (not elevated). windows-latest runs elevated, and the existing contract tests cover symlinks |
| S3 | `subst` on Z: (root, inner folder, nonexistent folder) | Resolves to the mapped folder in 0 ms; raw verdict false, canonical true |
| S4 | 8.3 short name | Not run: 8.3 names are disabled on this volume (the short name equals the long name). The existing contract test skips with `platform: windows-paths` |
| S5 | SMB loopback: `\\localhost\C$`, `\\127.0.0.1\C$`, `\\<machine>\C$`, `\\[::1]\C$` | All four return `null` in 0 to 15 ms. The machine has **no admin shares**: `AutoShareWks` is 0, `net share` lists only `IPC$`, although the Server service runs. So the spelling cannot be exercised here, and `null` here means "the share does not exist", not "the canonicalizer cannot resolve loopback" |
| S6 | `net use` to `\\localhost\C$` | Not run: system error 67 (network name not found), the same cause as S5. The UAC remote restriction was therefore not observable |
| S7 | Volume GUID path of the system volume, and the `\\?\C:\...` form | Both resolve to the plain DOS path; raw verdict false, canonical true |
| S8 | Dead share `\\192.0.2.1\share\x` (TEST-NET-1), 3 attempts on a worker thread | Attempt 1 returns `null` after **21 026 ms**; attempts 2 and 3 return `null` after 0 ms because Windows caches the failure. Minimum 0 ms, maximum 21 026 ms; the 60 s cap was never hit |
| S9 | Nonexistent subfolder, trailing separator, `..` segments, `..` through a missing folder | Each resolves to the plain canonical path; the raw verdict was already true, so these spellings are safe even without resolution |
| S10 | Mutex `Global\SavegameBunker.<SID>`: parent creates it, a child process asks for it | Parent `createdNew=True`. Child `createdNew=False`, no exception. Both processes ran not elevated, in session 1 |

Cross-session (RDP, fast user switching) cannot be exercised from one logon session. It is not run here.
OD25 covers it by rule: an `UnauthorizedAccessException` on open counts as "already running".

## Consequences

**(a) `LayoutChecker.ResolveTimeLimit` stays at the default of 3 s.** The slowest healthy local resolve was
15 ms (the failing loopback names, which are bounded by the local network stack); the rule raises the limit
only when a healthy resolve exceeds 1 s. The dead share shows why a limit is needed at all: one resolve
blocked for 21 s, which is seven times the limit. The wrapper must abandon the call at 3 s, mark the volume
slow until the call returns, and answer `null` (Unknown) for that volume meanwhile. Windows' own negative
cache makes the second call return at once, but the app cannot rely on it: the first call after a network
drop is the one the user waits for.

**(b) The loopback mapping stays, unverified on this host.** The admin shares do not exist here, so the
spike cannot show whether `\\localhost\X$` comes back as UNC or as `X:\`. Windows normally returns
`\\?\UNC\localhost\C$\...` for a handle opened through the share, which the canonicalizer strips to
`\\localhost\C$\...`, and that is not `C:\...`. The Task 4 mapping (`\\server\X$\rest` to `X:\rest` for a
loopback server, null for any other UNC path on a loopback server) therefore stays, as a fail-closed rule that
costs nothing when the spelling does not occur. The App test for it (plan 03-02) must skip with
`platform: windows-paths smb-loopback unavailable` when the admin share is absent, and runs on windows-latest,
where admin shares exist.

**(c) The Acceptance project does not reference App.** The Acceptance suite must keep running on Linux,
where the WPF-bound App assembly cannot load, so `V2Driver` keeps `PortablePathCanonicalizer`. The
Windows-only spellings (junction, `subst`, 8.3, SMB loopback) are proven in `SavegameBunker.App.Tests`
through `AppComposition.CreateEngine().Layout`, which is the same Core `LayoutChecker` the product runs, with
the real `WindowsPathCanonicalizer` behind it. This closes the open design point in STATE.md.

**(d) Mutex findings.** One `new Mutex(false, name, out createdNew)` is enough: the second process sees
`createdNew=False` and no exception, with no elevation difference between the two. The shipped guard may
therefore treat `createdNew=False` as "another copy runs" and `UnauthorizedAccessException` as the same, per
OD25. The mutex is per logon session only if the name is not prefixed `Global\`, and the spike used the
prefix; two sessions of one user share it by name. A mutex created in an elevated process and opened from a
non-elevated one of the same user was not exercised (not elevated here).

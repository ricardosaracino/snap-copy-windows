# Windows app audit — 2026-12-14

The follow-up review reproduced the previous 59 passing checks and found gaps in the transfer and packaging code. The source manifests specify **1.2.3.0** for x64. The local installation was **1.2.3.1** when the Explorer checks ran.

## Findings and fixes

- The earlier report described one transfer setup method, but the direct Explorer command still created a separate view. Both entry points now use [the same setup](../../App.xaml.cs).
- Earlier retry tests exercised callbacks without calculating the percentage shown in the app. [TransferProgress](../../TransferProgress.cs) now calculates the percentage for both the app and the tests. It ignores repeated and out-of-order reports within an attempt, drops unconfirmed bytes on failure, and requires every receipt before reporting 100%.
- A replacement installer could require a newer framework than the previous ZIP contained. Recovery copied incompatible files into the local dependency folder before reporting the error. The [bundle updater](../../Update-SideloadBundle.ps1) now resolves all missing requirements before extraction and preserves compatible local packages under different filenames.
- When the ZIP checksum was locked, a refresh could leave the new ZIP beside the old checksum. The updater now stages all three outputs and restores earlier replacements if a later one fails.

## Verification

All five suites passed. The **90 checks** include repeated archive integrity assertions for different recovery scenarios.

| Suite                                                                     | Passed | Coverage                                                                                         |
| ------------------------------------------------------------------------- | -----: | ------------------------------------------------------------------------------------------------ |
| [Uploads](../../tests/UploadRetry.Tests/Program.cs)                       |     16 | Retry limits, failed attempts, byte weighting, empty files, duplicate reports, final receipts    |
| [Activation errors](../../tests/ActivationError.Tests/Program.cs)         |      5 | Closed share hosts and unavailable windows                                                       |
| [Installed Explorer command](../../tests/ShellExtension.Tests/Program.cs) |     10 | COM activation, icon, menu state, file and folder selections                                     |
| [Sideload bundle](../../tests/SideloadBundle.Tests.ps1)                   |     46 | Missing or outdated runtimes, archive contents, checksum coverage, locked files, rollback        |
| [Store packaging](../../tests/StorePackaging.Tests.ps1)                   |     13 | Configuration mismatches, damaged packages, missing notices and DLLs, mismatched native identity |

The x64 Release builds passed for the Store development identity, the Store submission configuration, and sideloading. The submission check used the example identity and a temporary configuration set to 1.2.3.0. The two Store archives and the unsigned sideload package passed their structural checks. The submission and sideload tests ran in an isolated copy of the source.

The final updater rebuilt both the seven-entry unsigned bundle and the eight-entry self-signed bundle in temporary directories. The signed case started with the tracked download files alone. All archive entries and both ZIP digests verified. The MSIX bytes were unchanged in each case. Windows verified the signed installer against the included certificate on this PC and verified all three restored Microsoft runtimes.

Run instructions are in the [main README](../../README.md#contributing), [bundle guide](../../releases/latest/download/BUILD.md#test-bundle-generation), and [Store guide](SUBMISSION.md#validate-and-certify).

## Limits

The installed Explorer checks used the existing local package. The tracked signed download and installed copy predate the changes in this review. No live transfer, fresh installation, interactive UI test, or Windows App Certification Kit run was performed during this review. Store certification remains pending.

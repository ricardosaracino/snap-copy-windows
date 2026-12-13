# Upload Snap Copy manually

All local release files are in `releases/latest/download/`. The installer is `releases/latest/download/SnapCopyExplorer-x64.msix`.

Read the version, suggested tag, source commit, signing status, and test status from `build-info.json` in this folder:

```powershell
Get-Content -LiteralPath .\build-info.json -Raw | ConvertFrom-Json |
    Select-Object version, tag, sourceCommit, signingStatus, cleanMachineInstallTest
```

## Create the release

1. Complete signing and review the clean-machine test status in `build-info.json` before publishing.
2. Open [New release](https://github.com/ricardosaracino/snapcopy-explorer/releases/new).
3. Use the `tag` and `sourceCommit` from `build-info.json`. The commit must already exist on GitHub. Review `workingTreeChanges` as well: the listed commit alone does not contain uncommitted changes included in the build.
4. Use **Snap Copy** followed by the tag as the title, adding **self-signed test build** if applicable. Review `RELEASE-NOTES.md`, add this build's signing and test details, and paste it into the description.
5. Attach these files from `releases/latest/download/`:

   - `SnapCopyExplorer-x64.msix`
   - `SnapCopyExplorer-x64.zip`
   - `SnapCopyExplorer-x64.zip.sha256`
   - `README.md`
   - `SHA256SUMS.txt`
   - `SnapCopyExplorer.cer`, when included for a self-signed build
   - `TEST-RESULTS.md`, when installation tests have been recorded

6. For the latest-download URLs below, publish a full release and mark it as latest. If you mark a test build as a prerelease, use its versioned GitHub asset URL instead; latest-release links exclude prereleases.

Keep asset filenames unchanged. The ZIP contains the three required x64 runtimes and installation instructions. A standalone MSIX installation needs those runtimes installed already. Self-signed builds require certificate trust as described in `README.md`; the public `.cer` contains no private signing key.

## Download URLs after publication

```text
https://github.com/ricardosaracino/snapcopy-explorer/releases/latest/download/SnapCopyExplorer-x64.msix
https://github.com/ricardosaracino/snapcopy-explorer/releases/latest/download/SnapCopyExplorer-x64.zip
```

These links become available after publishing the release with those assets. See [GitHub's release-link documentation](https://docs.github.com/en/repositories/releasing-projects-on-github/linking-to-releases).

## Verify the prepared files

From `releases/latest/download/` in PowerShell:

```powershell
foreach ($line in Get-Content -LiteralPath .\SHA256SUMS.txt) {
    if ($line -notmatch '^([a-f0-9]{64})  (.+)$') { throw 'Invalid checksum line.' }
    $expected = $Matches[1]
    $file = $Matches[2]
    if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ine $expected) {
        throw "Checksum mismatch: $file"
    }
}
$zipChecksum = (Get-Content -LiteralPath .\SnapCopyExplorer-x64.zip.sha256 -Raw).Split(' ')[0]
if ((Get-FileHash -LiteralPath .\SnapCopyExplorer-x64.zip -Algorithm SHA256).Hash -ine $zipChecksum) {
    throw 'ZIP checksum mismatch.'
}
```

`SHA256SUMS.txt` covers the installer payload, including its dependencies and any test reports. The same files and checksum list are inside the ZIP. The ZIP's separate `.sha256` file covers the archive itself.

The four maintained Markdown documents in this directory are kept in Git. Generated installers, dependencies, metadata, checksums, and test reports are ignored. Preparing these files does not upload them, create a release, commit, or push code.

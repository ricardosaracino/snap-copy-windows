# Build and host the Windows installer

Run from the repository root on a Windows machine with the build tools listed in the main README:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-Sideload.ps1
```

This creates an **unsigned** x64 Release sideload build at `releases/latest/download/SnapCopyExplorer-x64.msix`. It uses `UapAppxPackageBuildMode=SideloadOnly`, rebuilds the native Explorer command, validates the package, and bundles the required Release runtimes. It does not install the app or publish anything.

All release files are kept in `releases/latest/download/`:

- `SnapCopyExplorer-x64.msix`: the installer, requiring signing before distribution.
- `Dependencies/x64`: matching Microsoft runtime packages.
- `README.md`: installation, update, usage, and troubleshooting instructions.
- `build-info.json` and `SHA256SUMS.txt`: provenance, signing status, and payload file hashes.
- `SnapCopyExplorer.cer`: public signing certificate, included only for a self-signed test build.
- `SnapCopyExplorer-x64.zip` and its `.sha256` file: the complete download bundle.
- `BUILD.md`, `UPLOAD.md`, and `RELEASE-NOTES.md`: build instructions, manual upload instructions, and a release-description draft.

Edit the four Markdown documents directly in this folder. They are kept in Git and carried forward unchanged by each build. There is no separate set of documentation templates. Version, suggested release tag, source commit, signing details, and test status are recorded in `build-info.json`.

The build stages work temporarily under `obj/Sideload`, then replaces `releases/latest/download/` only after packaging and any requested signing succeed. It preserves the documentation, removes the previous artifacts and temporary build files afterward, and leaves the previous release available if the build fails. A new build starts with its clean-machine test status set to **Not run**.

After updating an existing bundle's documentation or test reports, refresh its ZIP and checksums from the repository root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Update-SideloadBundle.ps1
```

This reads `releases/latest/download/` and updates the ZIP in place. The archive includes the installer, dependencies, all four release documents, license, metadata, checksums, and any test reports. It excludes the existing ZIP and its hash file.

The standalone package and ZIP use stable filenames suitable for GitHub release assets. The source SVG, signing private keys, and local Store configuration are not added to the bundle.

## Signing

Windows requires a valid signature and a trusted publisher for normal MSIX installation. Use a publicly trusted code-signing certificate or signing service for public downloads. A self-signed certificate is suitable only for test PCs where that certificate has been explicitly trusted. See [Microsoft's signing overview](https://learn.microsoft.com/en-us/windows/msix/package/signing-package-overview).

For an accessible code-signing certificate already in `Cert:\CurrentUser\My`, build and sign with its thumbprint:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-Sideload.ps1 `
    -Version 1.2.2.0 -CertificateThumbprint YOUR_CERTIFICATE_THUMBPRINT
```

The script derives the manifest publisher from the certificate subject, updates both generated manifests, and recompiles the native command for the same identity. It signs using SHA-256, requests an RFC 3161 timestamp, and requires `signtool verify /pa` to succeed before producing the final ZIP. The private key remains in its certificate provider; it is never exported or placed in the archive. `-TimestampUrl` can select your signing provider's timestamp service.

For a remote signing service, first build with `-Publisher 'EXACT CERTIFICATE SUBJECT'`. The certificate subject must exactly match the package publisher. Complete signing through your provider, verify the signature, update the bundle's signing status and checksums, and recreate the ZIP after signing. Do not host a ZIP containing the earlier unsigned package. A standard SignTool command alone does not configure a cloud signing service.

The default identity is the repository's `SnapCopy.Explorer` identity, separate from the Partner Center identity used by `Build-Store.ps1`. Keep the sideload publisher stable across updates. Changing the publisher changes the package family and is not an in-place update. `-Version` supports a four-part version ending in zero; choose a higher version for subsequent releases.

## Self-signed test builds

To create a local test-signing certificate and a signed bundle:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-Sideload.ps1 -SelfSigned
```

This creates a one-year, non-exportable RSA code-signing key in `Cert:\CurrentUser\My`. It exports only the public certificate as `SnapCopyExplorer.cer`, signs and timestamps the MSIX, and records the certificate thumbprint and file hash in `build-info.json`. The [installation README](README.md) contains the certificate trust instructions. The script verifies that Windows recognizes the expected signer; an untrusted-root result is expected until the certificate is trusted. It does not add the certificate to a trust store or install the app.

For subsequent builds, reuse the thumbprint printed by the first build and recorded in `build-info.json`:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-Sideload.ps1 `
    -SelfSigned -CertificateThumbprint YOUR_EXISTING_TEST_CERTIFICATE_THUMBPRINT
```

Keep this signing key on the build machine. Users must explicitly trust the included public certificate in `LocalMachine\TrustedPeople` before installation; that step requires administrator access. Label downloads as **self-signed test builds requiring manual certificate trust**. This is not a substitute for a publicly trusted code-signing certificate. [Microsoft's certificate guidance](https://learn.microsoft.com/en-us/windows/msix/package/create-certificate-package-signing)

## Verify before publishing

On a Windows PC or VM without Visual Studio or this repository's development registration:

1. Verify the signature and install from the full ZIP.
2. Confirm the dependencies install, the app launches, and **Share with Snap Copy** appears in Explorer.
3. Share two generated sample files through Explorer and Windows Share. Check consent, progress, the QR code, and downloading both files.
4. Test updating an earlier signed build and uninstalling the app.

The build's structural checks do not replace this test. No clean-machine installation or public-release validation is implied by a successful compilation.

## GitHub release and website link

Use the assets in `releases/latest/download/`. Its [UPLOAD.md](UPLOAD.md) lists the files to attach, and [RELEASE-NOTES.md](RELEASE-NOTES.md) contains a release description to review before pasting into GitHub. The four maintained Markdown documents are kept in Git; generated installers, dependencies, metadata, checksums, and test reports are ignored. Uploading release assets is a separate manual action.

Create the versioned release using the tag and source commit recorded in `build-info.json`. Attach the signed `SnapCopyExplorer-x64.msix`, the complete `SnapCopyExplorer-x64.zip`, its `.sha256`, and the bundle README. Publish only after signing and the clean-PC checks are complete. See [GitHub's release instructions](https://docs.github.com/en/repositories/releasing-projects-on-github/managing-releases-in-a-repository).

For a self-signed build, also attach `SnapCopyExplorer.cer` and clearly state that certificate trust is required. If you mark the GitHub release as a prerelease, link to its versioned assets; GitHub's `latest` links select a full release rather than a prerelease.

Use these stable links on `snapcopy.cc` after publication:

- [Windows download including runtimes](https://github.com/ricardosaracino/snapcopy-explorer/releases/latest/download/SnapCopyExplorer-x64.zip)
- [Standalone Windows installer](https://github.com/ricardosaracino/snapcopy-explorer/releases/latest/download/SnapCopyExplorer-x64.msix)

The `/download/` segment is required for a direct release-asset URL. Keep asset filenames unchanged in future releases. See [GitHub's release-link documentation](https://docs.github.com/en/repositories/releasing-projects-on-github/linking-to-releases).

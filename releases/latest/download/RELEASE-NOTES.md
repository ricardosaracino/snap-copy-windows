Snap Copy for Windows x64 shares files directly from Explorer and displays a QR code and download link.

Download `SnapCopyExplorer-x64.zip`, extract it, and follow its `README.md`. The ZIP includes the required runtimes. The standalone `SnapCopyExplorer-x64.msix` requires those runtimes to be installed already.

For a self-signed test build, trust the included public certificate using the administrator instructions in `README.md`, then install the app for your regular Windows user.

Before publishing this description, add the package version, signing status, and test coverage from the local records in `build-info.json` and `TEST-RESULTS.md`. These records are for preparing the release and are not part of the installation download.

`SHA256SUMS.txt` inside the ZIP covers the extracted installation files. `SnapCopyExplorer-x64.zip.sha256` covers the complete ZIP. Both checks are optional for installation.

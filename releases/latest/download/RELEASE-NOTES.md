Snap Copy for Windows x64 shares files directly from Explorer and displays a QR code and download link.

Download `SnapCopyExplorer-x64.zip`, extract it, and follow its `README.md`. The ZIP includes the required runtimes. The standalone `SnapCopyExplorer-x64.msix` requires those runtimes to be installed already.

For a self-signed test build, trust the included public certificate using the administrator instructions in `README.md`, then install the app for your regular Windows user.

The bundle's `build-info.json` records the package version, source commit, signing status, and clean-machine test status. Before publishing this description, add those details and the verified coverage and remaining checks from `TEST-RESULTS.md` when available.

`SHA256SUMS.txt` covers the installer payload and any test reports. `SnapCopyExplorer-x64.zip.sha256` covers the complete ZIP.

# Changelog

## Unreleased

## [1.2.4.0] - 2026-12-19

### Added

- Open Snap Copy from Start and drop files into the window or select **Choose files**. Use **Share with Snap Copy** in File Explorer to add files from other folders to the same selection.
- Review filenames, individual sizes, the file count and the total size before uploading. Hover over a thumbnail for a larger photo preview.
- Remove files from the selection without deleting the originals. Snap Copy keeps the first file with a given name, ignoring capitalization. Rename one file to include both.

### Improved

- Start each transfer by selecting **Upload**, including transfers from File Explorer and Windows Share. Canceling the upload notice returns you to the selection with all files intact.
- Upload files in order of last modification, oldest first. Files with matching timestamps keep their selection order.
- Keep the window size consistent as the upload finishes and the QR code appears.

### Fixed

- Prevent delayed progress updates from moving the progress bar backward. A retry resets only the current attempt, and progress reaches 100% only after every file succeeds.

### Security

- Ask users to review the updated notice before their next upload. It explains what the service receives, who can access shared files and when cleanup is scheduled. Open the privacy policy directly from **Privacy & sharing**.

### Breaking Changes

- Retire the standalone installer and ZIP bundle. Install [Snap Copy from the Microsoft Store](https://apps.microsoft.com/detail/9N5R51NHG5RN) for automatic updates. The Store app has separate settings from the local build. Keeping both installed can show two Explorer commands.

### Technical Changes

- Rename the solution and project to `snap-copy-windows.sln` and `snap-copy-windows.csproj`. Use `Run-SnapCopy.ps1` for local deployment and `Build-Store.ps1 -Preview` to check Store packaging without changing the installed app.
- Move Store packaging and validation into the .NET 9 tool in `Packaging/Tool/`. Check package identities, activation contracts, runtime dependencies, symbols and file integrity for the upload and companion test package.
- Validate and export five desktop screenshots, the app tile and the 4K hero image alongside the Store listing and privacy notes.
- Update QRCoder from 1.6.0 to 1.9.0.
- Expand regression coverage for selection order, photo preview placement, upload progress and package validation.
- Standardize source formatting and line endings with EditorConfig, Prettier, clang-format and Git attributes.

## [1.2.1.0] - 2026-12-16

### Added

- Share files from the File Explorer context menu or Windows Share on Windows 10 and 11 x64. Scan a QR code or copy one download link for the files that uploaded successfully.
- Follow the current filename and overall progress. Snap Copy retries each failed file once, continues with the remaining files and lists any failures at the end.
- Review the upload notice before the first transfer and reset approval in **Privacy & sharing**.

### Fixed

- Keep an active transfer and its download link available when File Explorer invokes Snap Copy again.

### Technical Changes

- Package the Windows app and native Explorer command together as an x64 MSIX. Add Store identity configuration, .NET Native builds, package checks and license notices.

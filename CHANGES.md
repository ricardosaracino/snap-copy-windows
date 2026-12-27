# Changelog

## Unreleased

### Added

- Document proposed Windows features and their acceptance tests in the [implementation handoffs](handoffs/README.md).

## [2.0.3.0] - Draft

### Improved

- Reuse the reviewed selection’s byte total when starting an upload. Draw QR codes one row at a time to avoid allocating a second full-size bitmap.
- Explain how to share the originals again when no files remain available and there is no other error to display.
- Clarify in the upload notice and Windows privacy policy that starting another transfer leaves existing uploads in place. Document the File Explorer confirmation with a screenshot and refresh the upload, result, overview and privacy images.

### Security

- Release the sender token as soon as the upload queue finishes. Continue checking file availability and expiry without write credentials.

### Technical Changes

- Share the app’s neutral colors, error text colors and dialog styling across the selection, key and transfer screens. Reuse the dialog content builder and remove redundant transfer state.
- Detach progress callbacks after each upload attempt and reuse the download address throughout the transfer.
- Rebuild the Explorer command when its manifest or native inputs change. Avoid recompiling it for repeated packaging steps with the same inputs.
- Check that each MSIX payload appears exactly once in the block map. Test omitted entries, duplicate files and repeated map entries on copies of the release packages.

## [2.0.2.0] - Draft

### Improved

- Use the same charcoal background (`#18181B`) for all dialogs and main cards.
- Ask **Start a new transfer?** when File Explorer sends files during an upload or while its result is open. **Cancel** keeps the current transfer. **Continue** stops any unfinished upload and opens the new files for review. Remove the inline warning that stayed above the QR code.

## [2.0.1.0] - Draft

### Added

- Add an inline Mermaid diagram and API route table to the README showing Windows entry points, public limits, upload components and both sharing modes.

### Improved

- Update the Windows privacy policy to explain what each sharing mode sends, how to reset upload approval, how Windows handles copied keys and links, and what happens to uploaded files when you cancel or close the app. Show both steps for resetting approval in the README with screenshots.
- Keep the selection total up to date as files change. Find the insertion point for out-of-order files with binary search while preserving the order of files with matching timestamps.
- Reduce memory use when preparing encrypted image previews by reusing the output buffer for upload.
- Select **Cancel Upload** to pause and see how many files finished. **Continue** resumes with the interrupted file and keeps confirmed progress. **Close** exits Snap Copy without deleting uploaded files.
- Match the web app’s font stack on Windows. Bundle Open Sans in regular, semibold and bold for offline use. Fall back to Segoe UI and then Arial for characters missing from Open Sans.
- Match the web app’s near-black background (`#09090B`) on the splash screen and around every card, including the Secure Copy key screen. Use an 8 px corner radius for main cards, buttons and fields. Keep a 16 px radius for dialogs, the QR code and the floating photo preview.
- Show a pointing hand over enabled buttons, including file actions, key visibility toggles and dialog buttons. Match the web app’s lighter primary and secondary button colors on hover and press without fading text or icons.
- Match the web app’s Tailwind v4 fuchsia (`#ED6AFF`) on primary controls, the privacy policy link, key selection, focus borders and progress bars. Use the same translucent accent for the drop area and transfer status badge.
- Update the Windows icons, splash screen and Microsoft Store artwork to match the app accent. Refresh the five Store screenshots and README overview with the current sharing controls. Display all five screenshots in Store order in the README, each linked to the full-size image. Add GitHub previews and alternate Store tiles.
- Use title case for action buttons, including **Choose Files** and **Copy Link**. Center the two equal-width buttons on the start and review screens with a fixed 12-pixel gap, even in wide windows. Keep the primary action on the right. Use the web app’s share icon for both **Standard Share** and **Secure Share**.
- Show a lock and **Private by Design** on the left of the start and review screens. Use 14 px semibold text for both footer actions and **Generate Passphrase**. Match the fuchsia color and hover behavior of **Generate Passphrase** and the review mode switch. In the upload notice, place **Cancel** and **Upload** 12 pixels apart.
- Align the start, upload and no-files screens with 32 px headings, 16 px supporting text and 52 px above the action buttons. Keep the sharing result compact so the QR code and link fit together.
- Give the file list a 4 px fuchsia scrollbar with a transparent track. Keep the wider drag area.
- Show the latest file warning during upload and the full list when the batch finishes. Show transfer errors once in muted, centered text below the heading when no files are available.
- Center the single **Close** button in **Privacy & sharing**. Show **Ask before uploading again** as a link only when upload approval is saved. Open the production privacy policy in all builds, including local development builds.
- Let the Secure Copy card expand with the window. Use matching black buttons for **Cancel** and **Choose Files**. Keep key fields dark while focused and fit the reveal buttons to their rounded edges.
- Explain that Secure Copy encrypts files before upload and the key stays on the device. Show the four-character minimum and matching key requirement above the fields. Recommend 16 or more characters for stronger protection. Keep **Continue** disabled until both keys are valid and match, without showing warnings while typing.

### Fixed

- Keep the link-copy retry button readable at the minimum window width by shortening its label to **Try Again**.
- Skip the resume prompt when the final file finishes as you cancel. Keep keyboard focus and the copied-link confirmation in place as individual files expire.
- Increase the default window height by 15 px so the QR code, a two-line share link and both buttons fit without scrolling.
- Prevent the key fields from flashing empty and gray when returning to file selection or review. Clear both fields when the key screen closes and show a progress indicator only if setup takes longer than 250 ms.
- Open File Explorer selections directly in file review. Show files as their details load and return to the start screen if none can be added.
- Copy a revealed key with **Ctrl+C** or **Copy key** and paste it into **Confirm key**. Exclude the copied key from Windows clipboard history and sync.
- Fix a crash when reopening Secure Copy after revealing a key or generating a passphrase. Reuse the window’s copy menu and detach the command when the key screen closes.

### Removed

- Remove **Files & expiry**, its deletion dialogs, the manual retry button and the inline cancellation message from the sharing screen. Keep automatic retries for temporary failures.

### Security

- Disable Windows screen capture for the Snap Copy window before showing the Secure Copy key screen. Keep the last key frame protected until the file selection screen has rendered, then restore the previous capture setting.

### Technical Changes

- Match upload receipts to listed files by `slug` in Standard and Secure Copy. Count available files and find the next expiry in one pass, ignoring unrelated entries. Before distributing this release, deploy the v2 API and compatible download pages. Verify that `GET /api/v2/environment` returns the public limits and both listing responses include `slug`.
- Wait for approval before copying the selection. Reuse the bundled word list while the key screen is open and validate matching keys after a single normalization of each field.
- Open the verified symbols entry directly during Store package validation. Test missing, mismatched and empty symbols archives, missing debug symbols and unexpected files without a release build. Keep temporary archives open while copying and editing them so other processes cannot interrupt the tests by locking a copy.
- Remove unused file and transfer deletion requests from the Windows client. Share the retry logic across attempts and the button setup across upload confirmation dialogs.
- Expand offline tests for selection order and totals, retry decisions, late cancellation, key confirmation, encrypted preview uploads, expiry and sender credential cleanup.
- Add `Run-SnapCopy.ps1 -LocalServer` for Debug deployments that use the API on localhost port 3000 and the web app on port 4200. Keep upload approval separate from the public service.

## [2.0.0.0] - Draft

### Added

- Open **Secure Copy** beside **Choose files** or from the file review screen, including after using **Share with Snap Copy** in File Explorer. Enter and confirm a key or generate a six-word passphrase. Return to Standard Copy without losing the reviewed selection.

### Improved

- Read public file and transfer limits without blocking startup. Skip oversized files before encryption, exclude rejected files from progress and explain size, count, filename, storage and server errors.
- Verify the file listing before showing a link or QR code. Track transfer access independently of individual file deadlines.

### Security

- Encrypt files, filenames and supported image previews locally with the web app’s v2 format. Send the key separately. The link and QR code contain neither the key nor sender credentials.
- Require sender credentials for uploads and manifest publication. Ask users to review the updated privacy notice once after upgrading.

### Breaking Changes

- Require the v2 service and a compatible web download page. Deploy the matching API and web app before distributing this version. Transfers from the earlier API cannot be resumed.

### Technical Changes

- Share the API v2 client, transfer queue, progress and retry handling between Standard and Secure Copy. Isolate key derivation, manifest creation, authenticated streams and WebP preview preparation in the secure layer.
- Add libsodium, WebP, the English passphrase word list and the desktop Visual C++ runtime. Verify that the package includes the new files and registers exactly one Explorer command. Add offline Windows transfer tests.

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

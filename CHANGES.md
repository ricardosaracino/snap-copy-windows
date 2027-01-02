# Changelog

## Unreleased

### Added

- Upload files as soon as you add them after approval. Ask again before the first automatic upload, even with a previous approval. Offer Standard Copy or Secure Copy when starting from File Explorer or Windows Share.
- Add more files to the same open link and reuse the Secure Copy key. Open the QR code and **Copy link** in a dialog from **Standard share** or **Secure share**. Closing the dialog keeps the transfer open.
- Delete a shared copy by file UUID or revoke the link and remove the whole transfer with **Delete all**. Ask for confirmation in Standard and Secure Copy. Keep local originals and copies already saved by recipients.
- Confirm Standard and Secure Reverse Copy saves after the final rename. Release failed downloads and show burn settings, confirmed removals and uncertain confirmations.

### Improved

- Keep thumbnails, progress, pause and resume controls, failures, burn settings, receipts and deletion in one sender list. Group **Cancel**, **Pause** and **Resume** at the top left, with **Delete all** and **Burn all** at the top right when available. Match the mode menu’s rounded hover and press effect. Keep the **Burn all** flame fuchsia. Individual flames still show each file’s setting. Stop unfinished uploads without closing the window or losing confirmed files.
- Start with a 694 × 848 client area. Let the lists and invitation QR code use the available space. Limit the sharing dialog to 384 px wide with a QR code up to 256 px square. Reduce the **Private by Design** label to 12 px.
- Keep the file rows and buttons in place when the 4 px progress bar appears or clears. Show transfer progress, deletions and burn changes above the rows. Show file selection progress at the bottom when the top bar is idle. Track only the current downloads and hide the bar after the last active save, even when files are pending. Move download **Cancel** above the rows and keep **Sequential** and **Download** in place. Left-align send and receive totals below the main buttons, with room for longer counts. Center final receive totals when the list is empty. Highlight only nonzero failure counts in red.
- Match the web selection and download icons with an outlined check circle and a download tray. Use the same 40 px controls and 12 px gaps as the sender. Below 440 px wide, put receive actions under the file details.
- Show each sender file’s size, local expiration date and time, and status below its name. Keep **Uploaded** and **Transferred** in green and errors in red. Update each row in place when its status or burn setting changes.

### Fixed

- Keep the mode menu, key fields, QR code and buttons centered inside the card when resizing or changing modes.
- Use the same slim fuchsia scrollbar for long file lists in both directions. Keep the wider drag area clear of row buttons.
- Update receive status and burn settings without replacing rows, resetting selections or fetching thumbnails again. Keep confirmed burns in the saved count after the rows disappear.
- Restore live receipt and invitation updates after extended outages. Ignore delayed changes from closed connections and stale end events.
- Keep a rejected ticket from closing a valid invitation. Stop the subscription while closing an invitation and resume it if closing fails.
- Preserve the sender’s deadline when a status response is invalid. Keep final transfer totals on screen after the last shared copy burns.

### Technical Changes

- Keep the [sender session](Transfer.cs) alive independently of the [QR dialog](ShareView.xaml). Test appending batches, cancellation, pause, receipts, burn settings and deletion with [offline Standard and Secure Copy tests](tests/Transfer.Tests/SenderTests.cs).
- Separate [WebSocket transport and frame validation](TransferSocket.cs) from [subscription retries and notification timing](TransferEvents.cs). Cover both event types with [offline tests](tests/Transfer.Tests/EventTests.cs).

## [2.2.0.0] - Draft

### Added

- Choose burn after download per file or with **Burn all** in Standard Copy and Secure Copy. Change eligible files from **View files** while the sharing window is open.
- Show live per-file transfer receipts and totals. Keep the totals when the last shared file burns. Browser receipts can precede a successful disk write.

### Improved

- Refresh private sender status after subscribing, reconnecting or returning to the window. Preserve the QR code during live updates and use HTTP checks if the socket disconnects.

### Security

- Keep the write and receipt grants in memory for the current window. Exclude them from download links and QR codes. Ignore the browser recovery token.
- Ask for upload approval again with the updated explanation of receipts and burn behavior. No new Windows permissions are required.

### Breaking Changes

- Require the updated v2 service before rollout. Creation must return distinct write and receipt grants. Uploads and status must include per-file burn flags. Reverse Copy listings must explicitly disable receipts and burn.

### Technical Changes

- Share ticket issuance, reconnects, revision checks and event coalescing between [receipt](handoffs/transfer-receipts.md) and [receive](handoffs/websockets.md) subscriptions. Test both modes with simulated responses.
- Set the Windows app, packaging manifest and Store configuration to 2.2.0.0.
- Clarify Git permissions and track each handoff in the [status index](handoffs/README.md).
- Align README navigation and privacy formatting. Add [agent instructions](AGENTS.md#start-here) for Windows activation, uploads and receiving.

## [2.1.1.0] - Draft

### Improved

- Keep other files and navigation available during individual and parallel downloads. Share the three-file limit across requests, skip unchecked files waiting in the queue and prevent duplicate saves. Lock the list and navigation during **Sequential** and keep cancellation available.
- Inset dialogs inside the main card and keep their buttons visible while longer notices scroll. Give file actions round hover backgrounds, gray for removal and fuchsia-tinted for download and selection.
- Show page and transfer errors below the heading in a shared dark section. Put key errors under the affected field and file errors in individual rows. Keep long lists of skipped or failed files scrollable.
- Use the same red for error messages, transfer failure icons, failed file statuses and failure counts. Keep normal progress and saved counts in their usual color.
- Update download progress without scanning the file list for every chunk. Track the next expiry and keep unchanged rows when the list refreshes.
- Refresh the Windows guide, download examples and Store screenshots. Add troubleshooting screenshots for connection failures, incorrect keys and failed downloads.

### Fixed

- Track each upload by its file UUID. A replacement gets its own selection, preview and download status even when the name, size and expiry match. Ignore late progress and cancel previews for removed files.
- Recheck the reviewed file UUID, metadata and expiry before saving. Discard the temporary file if the original disappears, changes or expires during the download, even if the service still lists it. Leave existing copies intact.
- Select only the app’s x64 Debug package when running locally so a newer dependency cannot be mistaken for Snap Copy.

### Breaking Changes

- Require the [file UUID contract](handoffs/file-uuids.md) on `/api/v2`. Before distributing this build, verify that Standard and Secure Copy return a unique `uuid` per file in upload receipts and listings and accept it on download and thumbnail routes. Public links and invitation codes still use the transfer UUID.

### Technical Changes

- Validate file UUIDs separately from filenames. Reuse the prepared Secure Copy upload on retry and authenticate originals and previews with the encrypted filename. Keep the v2 manifest and encryption format unchanged.
- Test receipt validation, replacements, stale requests, expiry and encrypted downloads with the offline HTTP filter.
- Share file-list styles, transfer validation and Secure Copy stream setup across sending and receiving. Consolidate invitation refresh and closure handling and remove redundant state updates.
- Separate package identity, dependencies, application registration and payload checks. Report missing manifest fields and invalid runtime versions.
- Share Explorer activation setup, reduce attribute queries for single items and test both commands against the same metadata and selection requirements.
- Share assertions across the five offline suites. Check specific failure types, retry behavior and malformed package metadata.
- Cover overlapping downloads, sequential cancellation, invalid counts, malformed grants and final uploads that arrive as an invitation closes.

## [2.1.0.0] - Draft

### Added

- Receive files on Windows with Reverse Copy. Start a Standard Copy or Secure Copy session, then scan a private QR code or open the upload link on the sending device.
- Start Standard Copy with **Receive with Snap Copy** on a folder or its background in File Explorer. Use the chosen folder for downloads and keep the download action explicit.
- Review incoming files, previews, sizes and expiry times. Select Windows Downloads once when receiving from the app. Remember the folder for both modes and save files at its root. Ask again if the location changes or access expires. Download up to three at once or choose Sequential.
- Show the scan instructions and reminder to keep the page open on separate lines, followed by the sender’s deadline. On the unlock screen, explain which key to enter and that it stays on the device. Left-align the deadline below these instructions and above the **Key** field. Omit the invitation deadline and folder path from the file list. Show **Pending** in orange, **Saved** in green and **Failed** in red below each file’s details. Return canceled files and retries to **Pending**. Omit the new filename when Windows resolves a naming conflict. Show the progress bar and saved and failed counts directly above the download buttons. Keep files available for download after the invitation expires and confirm before switching to a new File Explorer selection.
- Document proposed Windows features and their acceptance tests in the [implementation handoffs](handoffs/README.md).

### Improved

- Use sentence case for buttons throughout file selection, key setup, uploads, receiving and results. Keep **Secure Copy**, **Standard Copy** and **Private by Design** unchanged.
- Center **Choose files** on the start screen and use the same primary button style in review. Place **Private by Design** at the bottom right inside the card. Highlight its lock and label in fuchsia on focus or hover. Keep individual file sizes and remove the selection count and total size.
- Show the current mode in a larger header menu on every transfer screen. Keep selected files when changing send modes. Select the logo to start over, with a warning before discarding a key, selection, link or active transfer.
- Use the web hover color for primary actions, including **Sequential** and **Download**. Match the web app’s 14 px gray supplementary text across instructions, menus, dialogs, file details and progress. Keep distinct colors for errors and download status. Add space below the header, a rounded hover background behind the logo and mode selector, and a darker inset highlight with a hand cursor across each menu row.
- Use a 24 px gap above the buttons on the start, upload and result screens and below receive QR codes. Fit the receive code and spacing to shorter windows. Keep the buttons visible and allow scrolling when space runs out.
- Explain when the server does not support receiving files. Allow users to leave a failed invitation without a confirmation.
- Use the Snap Copy logo and heading on both key screens. Match the upload and receive icons to the menu, with arrows for Standard Copy and arrows inside shields for Secure Copy. Keep the same headings in both modes.
- Separate **Pause** and **Resume** from cancellation during Standard and Secure uploads. Resume from the interrupted file without resending confirmed files. Show the completed count while paused.
- Keep the upload running or paused when **Cancel** opens the confirmation. Update the file count while it is open. **Continue** dismisses the dialog and **Close** stops the transfer and closes the window.
- Show **Close** and **Copy link** below the QR code on **Ready to share**. Keep **Cancel** and **Copy link** below the receive code. Remove the separate URL field and copy the address used to generate the code. Show **Copied** for two seconds after each successful copy, then restore **Copy link** unless the action has changed.
- Share the key reveal control and file row styling across sending and receiving. Use round selection controls and keep the download buttons visible as the list scrolls.
- Update the Windows guide and privacy information. Refresh all five Store screenshots and show how to set a Secure Copy key, follow the upload and share the download link.

### Security

- Keep receive credentials out of download requests. Request capture protection for private codes and key entry, and exclude copied upload links from clipboard history and sync.
- Unlock Secure Copy files and previews locally. Check filenames, authenticated records and the latest file metadata before saving. Preserve existing files when names collide.

### Technical Changes

- Register and validate separate file and folder commands in every package identity. Test Explorer command visibility and selection resets.
- Subscribe to receive events with single-use tickets. Recheck file availability over HTTP after a notification or reconnect. Retry automatically if live updates or file checks fail.
- Cover receive requests, socket events, encrypted downloads, cancellation and safe file handling in the offline transfer suite. Test repeated pauses, late upload receipts, resuming during cleanup and closing while paused.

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

- Match upload receipts to listed files by their stored name identifiers in Standard and Secure Copy. Count available files and find the next expiry in one pass, ignoring unrelated entries. Before distributing this release, deploy the v2 API and compatible download pages. Verify that `GET /api/v2/environment` returns the public limits and both listing responses include the file identifiers.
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

# Agent instructions for Snap Copy Windows

## Start here

[README](README.md) · [Privacy policy](PRIVACY.md) · [License](LICENSE) · [Handoffs](handoffs/README.md) · [Changelog](CHANGES.md)

Run `git status --short` and review the relevant diff before editing. Preserve unrelated changes.

| Task          | Where to start                                                                                                                                                                                                              |
| ------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Activation    | Trace [App](App.xaml.cs), [Explorer commands](ShellExtension/ShareCommand.cpp) and the [package manifest](Package.appxmanifest) before changing how files enter the app.                                                    |
| Transfer flow | Follow [upload approval](UploadPrivacy.cs) into the [upload queue](UploadQueue.cs). For receiving, trace [ReceiveController](ReceiveController.cs), [events](TransferEvents.cs) and the [download queue](DownloadQueue.cs). |
| Verification  | Start with `dotnet run --project tests/Transfer.Tests` on Windows. Follow [build and test](#build-and-test) for activation, retry, packaging and shell checks.                                                              |

Run the applicable checks below after every edit. Work from the repository root in PowerShell. Limit formatting to files you changed.

## Git permissions

- Leave edits unstaged for review by default. A request to commit authorizes staging and committing the requested work. A request to push also authorizes the necessary commit and a normal push to the requested branch, including `main` when specified.
- Apply permission only to the repositories and changes in the current request. For a multi-project request, check each repository separately. Preserve unrelated staged, unstaged and untracked work.
- Review the diff, run applicable checks and verify the destination before pushing. If the remote advances, inspect the new commits and revalidate the combined result. Verify the remote commit and report any failed or skipped checks.
- Get separate explicit authorization for history rewrites, force pushes, tags, releases, signing, store submissions and deployments. A Git push alone grants none of these permissions.

## Handoff lifecycle

Use the [handoff index](handoffs/README.md) as the source of status. Read the relevant brief and check the current branch before resuming work. Keep one row per brief and update it in the same change as the work.

- **Planned** records a proposal. **In progress** means work has started. **Blocked** names the dependency and what would unblock it.
- **Partial** separates working behaviour from outstanding scope. **Implemented** requires a link to the implementation or delivered document and verification evidence. Record release status separately.
- **Archived** retains the history of a retired or superseded item. Link its replacement or explain why it ended. Reopen the existing item if work resumes.

For a new brief, use `handoffs/<topic>.md`. Record the goal, owning component, current behaviour, remaining work, relevant files, checks and results, and the next concrete action. Keep secrets and personal data out of examples. Use the existing guide directly when it already covers the topic.

## Project scope

- Work in `snap-copy-windows` only by default. Change another repository or run its tools only
  when the user explicitly includes that repository in the current task. This applies to
  Web, the API, Ops and every other project, including their documentation.
- Permission covers only the requested work and ends with that task. Never carry it forward
  to a later request. “Continue” keeps the current scope. “All instances” means all instances
  within the authorized repositories. A shared API contract does not expand that scope.
- When another project needs a matching change outside the current scope, finish the Windows
  work and report the dependency. Leave that project for its own maintainer.
- When a change affects the architecture shown in the [project README](README.md#architecture),
  update the inline Mermaid diagram, accompanying text and source links in the same task.
  Check node names, connections and API paths against the implementation, including Windows
  entry points, component dependencies and Secure Copy routes. Verify that the updated diagram renders.
- When the user explicitly includes Ops in the current task, follow `../snap-copy-ops/AGENTS.md`.
  Update the relevant sections of `../snap-copy-ops/README.md` for changes to production settings,
  deployment, verification or rollback. Preserve existing edits and use placeholders for secrets.
- Apply the same Git permissions to Ops when the request includes it. Report any remaining cross-project work.

## Before editing

- Read the applicable `.editorconfig` and `.gitattributes` rules. Check `.prettierrc`, `.prettierignore`, and `ShellExtension/.clang-format` for the file types they cover.
- Keep generated files and build output out of formatting passes. Preserve the local `Packaging/StoreConfig.json`, verified Store uploads and their matching symbols.
- The UWP app lists source files explicitly in `snap-copy-windows.csproj`. Update the project entries when adding, moving, or removing app code or XAML.

## Format and lint changed files

Replace example paths with the files you edited. Run a formatter only when its file list is nonempty.

- **C# and XAML code-behind** — Run `dotnet format whitespace . --folder --include .\App.xaml.cs`, then repeat with `--verify-no-changes`. For root C# files and `Packaging/Tool/*.cs`, use braces on control statements, keep opening braces on the same line, and preserve the configured Rider blank lines. Keep the tests' own spacing.
- **C# lint** — Run Rider or ReSharper inspections on changed UWP files when available. Check compiler diagnostics in the Windows build below. For .NET 9 packaging and test projects, also run `dotnet format .\Packaging.csproj --verify-no-changes --include .\Program.cs` from the owning project directory, substituting its project and source paths.
- **Explorer C++** — Run `clang-format -style=file -i ShellExtension/ShareCommand.cpp` and verify with `clang-format -style=file --dry-run --Werror ShellExtension/ShareCommand.cpp`. Keep the native build's `/W4 /WX` checks enabled.
- **JSON and Markdown** — Use the installed Prettier CLI. Run `prettier --write` and then `prettier --check` with the quoted, non-ignored paths. Preserve intentional Markdown hard breaks.
- **XAML, manifests, and MSBuild XML** — Match nearby layout, parse each edited file as XML, then build to validate XAML and project references. Keep markup extensions and significant whitespace intact.
- **PowerShell** — Check syntax with `[System.Management.Automation.Language.Parser]::ParseFile` without executing the script. If PSScriptAnalyzer is installed, run `Invoke-ScriptAnalyzer -Path .\ShellExtension\Build.ps1` with each edited script's path.

## Verify EditorConfig

Run `editorconfig-checker` on the changed paths if installed. Otherwise use a local script to check the effective rules per file. Verify UTF-8 without a BOM, LF endings, a final newline, space indentation, and no trailing whitespace where required.

- Use four spaces for C#, C++, XAML, PowerShell, solution, DEF, and RC files.
- Use two spaces for JSON, project files, app manifests, and runtime directives.
- Honour file-specific overrides, including Markdown trailing spaces. Review Rider-specific rules separately.

## Build and test

For app, XAML, packaging, or Explorer changes, use Visual Studio 2022 Developer PowerShell with UWP, packaging tools, MSVC v143, and Windows SDK 10.0.19041.0. Build with Visual Studio MSBuild so the UWP XAML and packaging targets are available.

```powershell
msbuild .\Packaging\SnapCopy.Package.wapproj /restore /p:Configuration=Debug /p:Platform=x64
```

For code or packaging changes, run the offline console tests with the .NET 9 SDK.

```powershell
dotnet run --project tests/UploadRetry.Tests
dotnet run --project tests/Transfer.Tests
dotnet run --project tests/ActivationError.Tests
dotnet run --project tests/Packaging.Tests
```

For Explorer changes, also run `dotnet run --project tests/ShellExtension.Tests -- --package <path-to-package>` with a trusted local `.msix` or `.msixupload` containing the changes when available. Keep deployment, live uploads, signing, and release builds separate from routine checks.

Use `Run-SnapCopy.ps1` for local development deployment. Microsoft Store is the only distribution channel. Keep PowerShell wrappers short and put Store packaging logic in `Packaging/Tool/`. Follow the [Store guide](docs/store/SUBMISSION.md) for a separate `Build-Store.ps1 -Preview` build and package checks. Preserve the Start entry, Windows Share target and both Explorer commands across identities.

You may always close or restart local Snap Copy for Windows test sessions without asking, even when doing so clears the current file selection.

When regenerating a release, review the [Store images](docs/store/LISTING.md#listing-assets) in `docs/store/` against the current app. Replace outdated screenshots, tile or hero artwork before building. Keep the filenames and screenshot order. Use sample files and a nonfunctional example link. Verify that the output `Listing` folder contains byte-for-byte copies of the seven PNGs and no obsolete `Desktop.png`. Review the README overview and social images under `docs/` when the interface or branding changes.

Fix issues introduced by the change, rerun affected checks, and review the diff. Never weaken rules to get a passing result. Report passes, failures, and skipped checks with reasons. If Windows tools are unavailable, complete the independent checks and identify what remains unverified.

## UI consistency

- Keep dialogs at least 12 px inside the main card at the default size. Scroll long dialog content independently of the buttons. Verify the full notice is reachable at 360 × 500.
- Use the shared 40 px round file actions with 12 px gaps in both lists. Give the receive flame the same width. Below 440 px, move all three receive controls under the file details. Keep glyph colors stable on hover and press. Use `SnapCopyInsetBrush` behind **×** and `HeaderGlowBrush` behind the download arrow and checkbox. Center a 16 px fuchsia circle or checked outline and a 16 px download arrow with a tray in the receive actions.
- During individual and parallel downloads, disable only rows actively saving. Limit overlapping requests to three saves and one per file. **Sequential** locks the list and navigation until the queue finishes. Keep **Cancel** and **Esc** available.
- Reuse the shared typography, colors, spacing and control styles in [App.xaml](App.xaml). Compare related screens at the same window size after UI changes.
- Align the icons, 32 px headings and 14 px supporting text on **Drop files anywhere** and **Receive files**. Use the shared 24 px `ScreenActionMargin` above their action buttons and below the receive QR code. On shorter receive screens, reduce the gap to 12 px when needed to keep the QR code at least 220 px tall. Preserve the tighter spacing after file lists and key fields.
- Use sentence case for all button labels, including text buttons and temporary states. Write **Choose files**, **Standard share**, **Secure share**, **Generate passphrase**, **Copy link**, **Try again** and **Start again**. Keep **Secure Copy**, **Standard Copy** and **Private by Design** exactly as written. After a successful link copy, show **Copied** for two seconds from the last copy, then restore **Copy link**. Keep screen headings in sentence case. Treat links, menu items and field labels separately when editing buttons.
- Use `SnapCopyAccentBrush` (Tailwind v4 **fuchsia-400**, `#ED6AFF`) for primary actions at rest. Use `PrimaryHoverBrush` (`#EF79FF`, the web hover color clipped to sRGB) on hover and press. Both **Sequential** and **Download** use the primary style. Keep **Cancel** secondary.
- Match the web app with the shared `SupplementaryText` style in [App.xaml](App.xaml). Use **14 px** and `SnapCopyBodyBrush` (**`#D4D4D8`**, `rgb(212, 212, 216)`) for all supplementary text, including screen instructions, key guidance, deadlines, menu descriptions, dialog copy, file details, previews and progress. Keep error and download status text at 14 px with their semantic colors.
- Keep one sender list for selection, upload, receipts and deletion. Choose a mode before sending. Require the current automatic-upload approval before the first batch. Add later batches to the same open link and reuse its Secure Copy key. **Standard share** and **Secure share** open the QR dialog. **Close** returns to the list.
- Keep **Cancel** and the upload **Pause** or **Resume** control above the scrolling rows on the left. Keep **Delete all** immediately left of **Burn all** on the right. Use the mode menu’s `HeaderAction` style for these controls. Enable the download **Cancel** action only during an active batch. Keep each list’s two large action buttons below the files. Left-align `ListTotals` below the buttons in both modes. Keep nonzero failure counts red. Below 620 px, place **Private by Design** below the sender totals on the right. Check that 35 uploads and 35 transfers fit on one line at the default width and that the controls and totals fit at 360 × 500.
- Put the original size, local expiration and status below each filename. Keep **Uploaded** and **Transferred** green (`DownloadSavedBrush`). Keep the **Burn all** flame fuchsia in both states. Individual file flames change from muted gray to orange (`DownloadPendingBrush`) when burn is on. Put a gray **×** after the flame. Confirm deletion of one shared copy or the entire transfer. Only **Delete all** revokes the link.
- Use the shared 4 px `TransferProgressBar` in the 12 px gap between the top controls and the scrolling rows. Keep the gap, rows, scroll offset and buttons fixed as progress appears and clears. Show determinate progress for transfers and indeterminate progress for deletion and burn changes. Show file selection progress at the bottom, above the buttons or start screen footer, when the top bar is idle. Track only the current group of downloads. Hide the bar after the last active save, even with pending or failed files. Check individual, overlapping and sequential downloads.
- Use `SnapCopyErrorBrush` for all in-app errors, failure icons, failed file statuses and failure counts. It matches Tailwind v4 **red-400** (`oklch(0.704 0.191 22.216)`, `#FF6467` in sRGB). Keep normal progress and saved counts in `SnapCopyBodyBrush`.
- Place page errors and error-screen messages in the shared [ErrorSection](ErrorSection.xaml) immediately under the heading, or under the Snap Copy header on screens without a title. Use `SnapCopyInsetBrush` (`#27272A`, `rgb(39, 39, 42)`) for the background. Left-align `InputError` immediately below its field. Keep each file error in the affected row, including skipped files and failed uploads. Leave 12 px above errors and 16 px before the action buttons on error states. Preserve native Windows error handling for File Explorer and Windows Share.
- Use `SnapCopyMutedBrush` (`#A1A1AA`, `rgb(161, 161, 170)`) for muted controls and icons. Keep **Private by Design** at the bottom right inside the card. Its 10 px lock and 12 px semibold label are muted at rest and fuchsia-400 on keyboard focus, hover and press.
- Show the current mode in the shared header and leave 12 px below it on every screen. Keep the logo, menu label and chevron fuchsia-400. Give both header controls the same rounded `HeaderGlowBrush` (`#201B24`) background on hover and press. Highlight menu rows with `SnapCopyInsetBrush` (`#27272A`) inset 4 px from the border. Show the hand cursor over the entire enabled row, including the icon and description. Use 16 px semibold for the menu label and 14 px semibold for **Generate passphrase**. Only the **Snap Copy** logo goes home. Check the longest label in narrow windows. Keep **Receive with Snap Copy** a direct Standard Copy command for folders and folder backgrounds.
- Save files only on a download action. For both app receive modes, ask for the Windows Downloads folder once. Reuse the user’s grant while it matches `UserDataPaths.GetDefault().Downloads`. Save in that folder itself. Packaged UWP apps using `DownloadsFolder.CreateFileAsync` get an app-specific subfolder. Verify the destination in a packaged build. Keep the selected folder when starting from File Explorer, including after a receive mode switch.
- Use a default client size of 694 × 848. Fill the available height and avoid page scrolling at that size. Keep the width limit on the `TransferPage` scroll viewer. Check that headers, QR codes, fields and buttons stay centered when switching modes above and below 694 px. Limit the **Ready to share** dialog to 384 px wide and the QR code to 256 px square. Verify that the code fits at 360 × 500 with **Close** on the left and **Copy link** on the right beneath it in both sharing modes. Match the receive icons to the menu. On the invitation, show **Scan on sending device.** and **Keep this page open until all files arrive.** on separate lines, followed by the sender’s local deadline. On the unlock screen, left-align the key instructions under the header. Put the deadline directly below them, above the **Key** label and input. In the received-files list, omit the deadline, folder path and **Lock**. Under each file’s details, show **Pending** in orange (`#FF8904`), **Saved** in green (`#05DF72`) or **Failed** in red (`#FF6467`). Use the shared download brushes. Keep canceled downloads pending and omit renamed filenames. Keep the saved, failed and burned counts in the list footer. Center the final counts under **Receive files** when the last row disappears. Update status and burn settings in place without reloading previews or resetting selection. Count a confirmed burn once toward saved files after its row disappears. Scale the receive QR code down as needed to fit the available height. Preserve scrolling for long file lists, very short windows and extra messages.

## README screenshots and architecture

- Check the visible labels in all five `docs/store/` screenshots against the sentence-case rule and the running app. Verify **Choose files** on the start screen and sender list, **Standard share** in the list and photo preview, **Cancel** followed by **Pause** at the top left during upload, and **Copy link** in the QR dialog. Check that **Pause** switches to **Resume** when paused. Check the corresponding README and privacy screenshots whenever labels change.
- When the UI or branding changes, refresh any outdated [Store screenshots](docs/store/LISTING.md#listing-assets) and the [README overview](docs/snap-copy-windows.png) in the same change. Preserve the supplied backgrounds and use sample files with an inactive link and QR code.
- Keep all five Store screenshots in listing order below the [README](README.md) introduction. Use a table without headings, with two images in each of the first two rows and the fifth spanning both columns. Give each image descriptive alt text and link it to its full-size original.
- Follow the [project scope](#project-scope) rules for architecture changes. Regenerate any linked diagram image from the same Mermaid block. Preview the README at desktop and mobile widths and check that the screenshots, diagram and links work.

## Documentation and handoff

- Keep the README introduction and navigation above the detailed sections. Preserve section anchors, examples and third-party notices.
- Check relative links, heading targets and the final diff. Keep policy wording and licensing terms intact during layout changes.
- Summarize the change, checks run, remaining risks and next step if work is unfinished. Record the activation path and whether the check used a development build or a Store package.

## Commit messages

- For uncommitted work, suggest one message covering the requested changes.
- Review staged and unstaged changes with `git diff --cached` and `git diff`. Check
  `git status --short --untracked-files=all` for new files. Summarize the net changes against
  `HEAD` with `git diff HEAD` and include untracked project files. Omit edits that cancel each other out.
- For similar changes across Snap Copy projects, follow the user's example or a recent matching
  commit in a repository authorized for the current task. Reuse the title, bullet wording, and
  order for shared changes.
- Adapt the version and project-specific details to match the pending changes.
- Start with a concise, descriptive title summarizing the overall changes.
- Separate the title from the bullet points with a blank line.
- Format supporting details as bullet points using `-`.
- Use concise, imperative language (Add, Fix, Update, Remove, Refactor).
- Use one bullet point per logical change.
- Group related changes together.
- Avoid unnecessary implementation details.
- Do not include conventional commit prefixes, emojis, trailing periods, or AI attribution.
- Provide the entire commit message in a single code block for easy copying.

### Version bump example

```text
Bump application version to 1.0.1.0

- Update both Windows manifests and the Store configuration
- Record the release in both changelogs
```

## Changelog and release notes

Maintain two changelog files in the project root.

- `CHANGES.md` — Complete GitHub release history without store restrictions.
- `CHANGES_STORE.md` — Concise, user-facing release history formatted for the applicable store.

### During development

- Automatically update both files whenever relevant changes are made.
- Create missing files with `# Changelog` and `## Unreleased`.
- Record pending changes under `## Unreleased`.
- Consolidate related changes and avoid duplicate entries.
- Update existing entries when refining the same feature.
- Remove pending entries for reverted changes.
- Preserve unrelated entries and previously published release history.
- Keep version numbers consistent across both files.
- Never require a separate request to update either changelog.

### GitHub release notes (CHANGES.md)

- Maintain a comprehensive history without character limits.
- Include features, improvements, bug fixes, performance optimizations, security updates, breaking changes, dependency updates, and technical improvements.
- Include relevant architectural, infrastructure, and build changes.
- Document required migration or upgrade steps.
- Use descriptive Markdown bullet points.
- Group changes under the following headings, omitting empty sections.
  - `### Added`
  - `### Improved`
  - `### Fixed`
  - `### Removed`
  - `### Security`
  - `### Breaking Changes`
  - `### Technical Changes`
- Format entries for direct use in GitHub Releases.

### Store release notes (CHANGES_STORE.md)

- Maintain a concise summary of user-facing changes.
- Use short, plain-language bullet points.
- Describe changes from the user's perspective.
- Prioritize significant features, improvements, and bug fixes.
- Exclude internal implementation details, refactoring, tests, formatting, and maintenance unless they directly affect users.
- Avoid technical jargon, promotional language, and unnecessary detail.
- Apply the applicable store's character limits to each version independently.
- Consolidate or shorten entries as necessary without removing details from `CHANGES.md`.
- Keep release notes ready to copy and paste into the applicable store.

### Store-specific requirements

- **Google Play**
  - Maximum 500 Unicode characters per language.
  - Include the appropriate Play Console locale tags on separate lines.
  - Avoid promotional language.

- **Chrome Web Store**
  - Provide a short version heading and concise bullet points.
  - Preserve the existing store listing description.

- **Microsoft Store**
  - Maximum 1,500 characters for the What's New section.
  - Leave the section blank for the first submission.

### When preparing a release

For each new release, automatically increment the third component (patch) by one and keep the fourth component at zero. For example, `1.0.0.0` becomes `1.0.1.0`. Reuse the same version when updating the release draft or rebuilding that release.

1. Verify the current version against the project's release configuration. Follow the [Store guide](docs/store/SUBMISSION.md) to synchronize the new version across both manifests, Store configuration and release documentation.
2. If the version is unclear, leave entries under `Unreleased` and report the discrepancy.
3. Compare changes against the last published version when available.
4. Move applicable entries in both files under `## [VERSION] - Draft`.
5. Reuse existing drafts and prevent duplicate version headings.
6. Leave future changes under `## Unreleased`.
7. Verify that both files accurately represent the same release.
8. Validate store character limits, including spaces and line breaks.
9. When publication is confirmed, replace `Draft` with the actual release date in `YYYY-MM-DD` format.
10. Keep releases in reverse chronological order.

### Release restrictions

- Never invent changes, version numbers, or release dates.
- Leave major and minor version changes to the user. Keep the release version unchanged during routine development and preview builds.
- Never apply store restrictions to `CHANGES.md`.
- Never modify previously published release history unless explicitly requested.
- Follow [Git permissions](#git-permissions) for commits, pushes and releases.

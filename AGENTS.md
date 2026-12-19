# Snap Copy for Windows

Run the applicable checks below after every edit. Work from the repository root in PowerShell. Limit formatting to files you changed and preserve unrelated edits.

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
dotnet run --project tests/ActivationError.Tests
dotnet run --project tests/Packaging.Tests
```

For Explorer changes, also run `dotnet run --project tests/ShellExtension.Tests -- --package <path-to-msixupload>` when a trusted local package containing the changes is available. Keep deployment, live uploads, signing, and release builds separate from routine checks.

Use `Run-SnapCopy.ps1` for local development deployment. Microsoft Store is the only distribution channel. Keep PowerShell wrappers short and put Store packaging logic in `Packaging/Tool/`. Follow the [Store guide](docs/store/SUBMISSION.md) for a separate `Build-Store.ps1 -Preview` build and package checks. Preserve the Start entry, Windows Share target and Explorer command across identities.

When regenerating a release, review the [Store images](docs/store/LISTING.md#listing-assets) in `docs/store/` against the current app. Replace outdated screenshots, tile or hero artwork before building. Keep the filenames and screenshot order. Use sample files and a nonfunctional example link. Verify that the output `Listing` folder contains byte-for-byte copies of the seven PNGs and no obsolete `Desktop.png`. Review the README overview and social images under `docs/` when the interface or branding changes.

Fix issues introduced by the change, rerun affected checks, and review the diff. Never weaken rules to get a passing result. Report passes, failures, and skipped checks with reasons. If Windows tools are unavailable, complete the independent checks and identify what remains unverified.

## Commit Messages

- Never create or amend a Git commit.
- Leave all changes uncommitted for manual review.
- Always provide a suggested commit message after completing changes.
- Start with a concise, descriptive title summarizing the overall changes.
- Separate the title from the bullet points with a blank line.
- Format supporting details as bullet points using `-`.
- Use concise, imperative language (Add, Fix, Update, Remove, Refactor).
- Use one bullet point per logical change.
- Group related changes together.
- Avoid unnecessary implementation details.
- Include only changes made during the current task.
- Do not include conventional commit prefixes, emojis, trailing periods, or AI attribution.
- Provide the entire commit message in a single code block for easy copying.

### Example

```text
Improve application functionality and simplify the build process

- Add automated build and validation steps
- Update configuration for development and production environments
- Simplify existing functionality and remove duplicate logic
- Update documentation and related instructions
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

1. Verify the target version against the project's release configuration.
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
- Never automatically increment version numbers.
- Never apply store restrictions to `CHANGES.md`.
- Never modify previously published release history unless explicitly requested.
- Never commit changes.
- Never create tags, push, upload, or publish releases without explicit authorization.

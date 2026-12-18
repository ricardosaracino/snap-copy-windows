# Windows icon assets

The Windows icon pack comes from `snapcopy-explorer-windows-icons.zip`.
The artwork uses fuchsia `#E879F9`, with transparency around the sheets,
between them, and inside the lightning bolt.

Both projects package the qualified logo PNGs and `Splash.png`. Windows
resolves the logical resource names in the manifests using the supplied
`.scale-*` and `.targetsize-*` files. Keep the source preview here and
the [Store listing artwork](../docs/store/LISTING.md#listing-assets) in `docs/store/`.

| Asset                                                                 | Use                                                                     |
| --------------------------------------------------------------------- | ----------------------------------------------------------------------- |
| `Square44x44Logo.png`                                                 | App list, taskbar, and window switching                                 |
| `Square150x150Logo.png`                                               | Medium Start tile                                                       |
| `Square71x71Logo.png`, `Square310x310Logo.png`, `Wide310x150Logo.png` | Other Start tile sizes                                                  |
| `StoreLogo.png`                                                       | Package and Store logo                                                  |
| `SnapCopyExplorer.ico`                                                | App executable and Explorer command DLL, 15 sizes from 16 to 256 pixels |
| `SnapCopyExplorer.svg`                                                | Editable vector source                                                  |
| `SnapCopyExplorer.png`                                                | 512-pixel source preview                                                |
| `Splash.png`                                                          | Existing splash screen                                                  |

Keep all three target-size variants, even when their image bytes match:

- `Square44x44Logo.targetsize-{size}.png`: default shell icon.
- `Square44x44Logo.targetsize-{size}_altform-unplated.png`: transparent dark-theme icon.
- `Square44x44Logo.targetsize-{size}_altform-lightunplated.png`: transparent light-theme icon.

The alternate forms prevent Windows from adding a background plate on the
taskbar and Start menu. A transparent PNG and the manifest's
`BackgroundColor="transparent"` alone do not provide these shell variants.
When updating the artwork, update all sizes and theme variants together.
`ShellExtension/Build.ps1` embeds the supplied ICO directly, so its small
icon frames are preserved instead of being generated from one PNG.

See [Microsoft's app icon guidance](https://learn.microsoft.com/en-us/windows/apps/design/iconography/app-icon-construction#app-icon).

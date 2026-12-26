# Snap Copy for Windows artwork

The app and Windows icons use Tailwind v4 fuchsia `#ED6AFF`. The [Windows icon guide](../Assets/README.md) lists the files used by the app, Start, the taskbar and File Explorer. The supplied artwork is based on [Snap Copy for Windows at ead821f](https://github.com/ricardosaracino/snap-copy-windows/tree/ead821f7f8e7a8cf7732e72a6d2d7917396f1737).

## Screenshots and previews

| Use                   | Artwork                                                                                                                              | Size in pixels |
| --------------------- | ------------------------------------------------------------------------------------------------------------------------------------ | -------------- |
| README                | [Photo preview and sharing result](snap-copy-windows.png)                                                                            | 1440 × 810     |
| Windows privacy guide | [Private by Design](privacy-start.png) and [Privacy & sharing](privacy-and-sharing.png)                                              | 550 × 761      |
| Microsoft Store       | [Five screenshots in listing order](store/LISTING.md#listing-assets)                                                                 | 1920 × 1080    |
| Microsoft Store       | [Hero](store/snap-copy-super-hero-3840x2160.png)                                                                                     | 3840 × 2160    |
| GitHub                | [Windows title](github/snap-copy-windows-github-1280x640.png) or [logo only](github/snap-copy-windows-github-logo-only-1280x640.png) | 1280 × 640     |
| Social                | [Landscape](snap-copy-social-1200x630.png)                                                                                           | 1200 × 630     |
| Social                | [Square](snap-copy-square-1080x1080.png)                                                                                             | 1080 × 1080    |

The [README](../README.md) displays all five Store screenshots in listing order. The separate [overview](snap-copy-windows.png) pairs the third and fifth screens. Both use a simulated transfer of [14 sample photos](../tests/fixtures/photos/README.md) and the same inactive `snapcopy.example` link. Follow the [artwork and privacy review](store/SUBMISSION.md#artwork-and-privacy-review) when refreshing the screenshots.

The [privacy walkthrough](../README.md#privacy-and-upload-approval) shows the empty start screen and the dialog with approval saved. Capture only the app window. Keep the two walkthrough images here, outside the Store listing directory.

The [new transfer prompt](new-transfer.png) shows what happens when File Explorer sends another selection while a download link is open. Capture the dialog without a real link or QR code. Keep this image outside the Store listing too.

## Store icons

The [active 300 × 300 tile](store/AppTile.png) and five `Assets/StoreLogo.scale-*.png` files use the transparent set. [Compare both backgrounds](store-icons/compare.png) at full and reduced sizes.

| Background                          | Listing tile                                       | Package logos                                  |
| ----------------------------------- | -------------------------------------------------- | ---------------------------------------------- |
| Transparent                         | [AppTile.png](store-icons/transparent/AppTile.png) | [Five scales](store-icons/transparent/Assets/) |
| Rounded black square at 50% opacity | [AppTile.png](store-icons/black-50/AppTile.png)    | [Five scales](store-icons/black-50/Assets/)    |

To switch sets, copy the chosen tile to `docs/store/AppTile.png` and its five package logos to `Assets/`. Keep the taskbar and Explorer icons transparent. Only the five screenshots, active tile and hero belong in the [Store listing](store/). Keep alternate tiles, the comparison image and promotional previews outside that folder.

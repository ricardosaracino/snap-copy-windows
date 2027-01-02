# Snap Copy for Windows artwork

The app and Windows icons use Tailwind v4 fuchsia `#ED6AFF`. The [Windows icon guide](../Assets/README.md) lists the files used by the app, Start, the taskbar and File Explorer. The supplied artwork is based on [Snap Copy for Windows at ead821f](https://github.com/ricardosaracino/snap-copy-windows/tree/ead821f7f8e7a8cf7732e72a6d2d7917396f1737).

## Screenshots and previews

| Use                   | Artwork                                                                                                                              | Size in pixels |
| --------------------- | ------------------------------------------------------------------------------------------------------------------------------------ | -------------- |
| README                | [Secure Copy invitation and received files](snap-copy-windows.png)                                                                   | 1440 × 810     |
| Sender receipts       | [Sender list, burn settings and deletion](transfer-status.png)                                                                       | 550 × 761      |
| Upload controls       | [Pause and resume](upload-paused.png)                                                                                                | 550 × 761      |
| Secure Copy           | [Set the key](secure-key.png), [upload progress](secure-upload.png) and [share the link](secure-ready.png)                           | 550 × 761      |
| Reverse Copy          | [Private invitation](receive.png), [unlock](receive-unlock.png) and [review](received-files.png)                                     | 550 × 761      |
| Download controls     | [Save one file](download-active.png) and [save sequentially](sequential-active.png)                                                  | 550 × 761      |
| Error examples        | [Upload](upload-error.png), [key entry](receive-key-error.png) and [downloads](download-errors.png)                                  | 550 × 728      |
| Windows privacy guide | [Private by Design](privacy-start.png) and [Privacy & sharing](privacy-and-sharing.png)                                              | 550 × 761      |
| Microsoft Store       | [Five screenshots in listing order](store/LISTING.md#listing-assets)                                                                 | 1920 × 1080    |
| Microsoft Store       | [Hero](store/snap-copy-super-hero-3840x2160.png)                                                                                     | 3840 × 2160    |
| GitHub                | [Windows title](github/snap-copy-windows-github-1280x640.png) or [logo only](github/snap-copy-windows-github-logo-only-1280x640.png) | 1280 × 640     |
| Social                | [Landscape](snap-copy-social-1200x630.png)                                                                                           | 1200 × 630     |
| Social                | [Square](snap-copy-square-1080x1080.png)                                                                                             | 1080 × 1080    |

The [README](../README.md) displays all five Store screenshots in listing order. The Store example sends [14 sample photos](../tests/fixtures/photos/README.md). The separate [overview](snap-copy-windows.png) shows a Secure Copy invitation and three of those photos arriving on Windows. Use inactive `snapcopy.example` addresses for all screenshots and a dummy upload token for receive codes. Follow the [artwork and privacy review](store/SUBMISSION.md#artwork-and-privacy-review) when refreshing the screenshots.

The [troubleshooting examples](../README.md#troubleshooting-a-transfer) show the window content without the system title bar. Capture all three at the same size using simulated failures. In the download example, use the first four sample photos in order and show two failed rows, one saved photo and one pending photo. Use a dummy key for the unlock example.

The [transfer menu](transfer-menu.png) shows all four modes before files are selected. The [switch confirmation](switch-mode.png) shows the warning before leaving the current link. Keep these and the error examples outside the Store listing.

Show the gray hover circle around **×** in the Store review screenshot and the fuchsia tint behind a download arrow in the receive walkthrough. Use sample progress for the download examples. Show the remaining rows available during a single save and the list disabled during **Sequential**. Show **Cancel** above the files in both examples. In all four modes, keep totals below the main buttons.

The [Secure Copy walkthrough](../README.md#choose-who-can-read-the-files) uses the same sample photos as the Store listing. Keep both key fields empty and verify that the QR dialog opens the inactive `/secure/download/` example link.

The [privacy walkthrough](../README.md#privacy-and-upload-approval) shows the empty start screen and the notice explaining automatic uploads. Capture only the app window. Keep the two walkthrough images here, outside the Store listing directory.

The [new transfer prompt](new-transfer.png) shows what happens when File Explorer or Windows Share starts a new transfer. Capture the dialog without a real link or QR code. Keep this image outside the Store listing too.

## Store icons

The [active 300 × 300 tile](store/AppTile.png) and five `Assets/StoreLogo.scale-*.png` files use the transparent set. [Compare both backgrounds](store-icons/compare.png) at full and reduced sizes.

| Background                          | Listing tile                                       | Package logos                                  |
| ----------------------------------- | -------------------------------------------------- | ---------------------------------------------- |
| Transparent                         | [AppTile.png](store-icons/transparent/AppTile.png) | [Five scales](store-icons/transparent/Assets/) |
| Rounded black square at 50% opacity | [AppTile.png](store-icons/black-50/AppTile.png)    | [Five scales](store-icons/black-50/Assets/)    |

To switch sets, copy the chosen tile to `docs/store/AppTile.png` and its five package logos to `Assets/`. Keep the taskbar and Explorer icons transparent. Only the five screenshots, active tile and hero belong in the [Store listing](store/). Keep alternate tiles, the comparison image and promotional previews outside that folder.

# Live gallery for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/live-gallery.md) · [Event protocol](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/WEBSOCKETS.md)

## Current behavior

[ReceiveController](../ReceiveController.cs) coalesces [change notifications](websockets.md) and checks the latest HTTP listing. It tracks the next expiry and indexes current files by [UUID](file-uuids.md). [ReceiveView](../ReceiveView.xaml.cs) keeps the selection, progress and preview for unchanged rows. A changed burn setting updates the [flame and hint](../ReceiveItem.cs) in place. A replacement cancels the old preview and ignores late updates.

The [download queue](../DownloadQueue.cs) holds the reviewed list steady until the last overlapping request finishes. Each save rechecks the file and its burn setting before renaming the temporary copy. Windows then refreshes the list, including arrivals during the batch. Removing a row leaves any saved copy on disk.

## Proposed extension

Show new arrivals separately while the current batch runs. Keep keyboard focus and scroll position stable when rows change order.

## Acceptance

The [offline tests](../tests/Transfer.Tests/ReceiveTests.cs) cover burn changes and stale versions in both modes. In the Windows XAML preview, changing burn preserved the same row, image, selection and scroll offset. A replacement requested one new thumbnail. Confirmed burns stayed in the totals when the last row disappeared. In both modes, the [progress bar](../docs/download-active.png) cleared after a single save with [other files pending](../docs/received-files.png). The top **Cancel** button, rows, scroll offset and footer totals stayed in place as progress appeared and cleared. Overlapping and sequential downloads kept progress for the current group of saves.

Replace a name during download, delete the final file, verify automatic updates and reconnect after suspension. Confirm old completion cannot mark a replacement saved.

**Cross-client check [LG](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md#scenarios)** — Add, replace and remove files while one is saving. Preserve progress, selection and scroll for unchanged revisions. Rejoin after a missed event.

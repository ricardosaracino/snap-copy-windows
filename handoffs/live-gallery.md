# Live gallery for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/live-gallery.md) · [Event protocol](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/WEBSOCKETS.md)

## Current behavior

[ReceiveController](../ReceiveController.cs) coalesces [change notifications](websockets.md) and checks the latest HTTP listing. It tracks the next expiry and indexes current files by [UUID](file-uuids.md). [ReceiveView](../ReceiveView.xaml.cs) keeps the selection, progress and preview for unchanged rows. It cancels obsolete previews and ignores late updates for a replaced file.

The [download queue](../DownloadQueue.cs) holds the reviewed list steady until the last overlapping request finishes. Each save rechecks the file before renaming the temporary copy. Windows then refreshes the list, including arrivals during the batch. Removing a row leaves any saved copy on disk.

## Proposed extension

Show new arrivals separately while the current batch runs. Keep keyboard focus and scroll position stable when rows change order.

## Acceptance

Replace a name during download, delete the final file, verify automatic updates and reconnect after suspension. Confirm old completion cannot mark a replacement saved.

**Cross-client check [LG](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md#scenarios)** — Add, replace and remove files while one is saving. Preserve progress, selection and scroll for unchanged revisions. Rejoin after a missed event.

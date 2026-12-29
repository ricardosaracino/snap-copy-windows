# Live gallery for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/live-gallery.md) · [Event protocol](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/WEBSOCKETS.md)

Display new incoming files without rebuilding the download queue.

Requires versioned snapshots and transfer events.

Related handoffs — [File UUIDs](file-uuids.md) · [Shared WebSockets](websockets.md)

## Integration points

Keep the existing receipt availability checks in `TransferApi.cs`. Update the current `ReceivedFile` and `ReceiveView` mapping to reconcile by file UUID.

## Implementation

1. Coalesce updates on the UI thread. Merge selection, progress, preview and saved state by file UUID within the transfer. Reuse state only for an unchanged revision. Cancel obsolete preview work and ignore stale completion callbacks.
2. Preserve keyboard focus, ordering and scroll. Mark additions outside a running batch. Remove remote availability on expiry while keeping a completed local file intact.

## Acceptance

Replace a name during download, delete the final file, verify automatic updates and reconnect after suspension. Confirm old completion cannot mark a replacement saved.

**Cross-client check [LG](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md#scenarios)** — Add, replace and remove files while one is saving. Preserve progress, selection and scroll for unchanged revisions. Rejoin after a missed event.

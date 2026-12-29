# Snap Copy Windows handoffs

[Shared proposal](https://github.com/ricardosaracino/snap-copy-proposal) · [Roadmap](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/ROADMAP.md) · [All projects](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/README.md) · [Acceptance tests](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md)

The original proposals were based on [main at 0c0a9b3](https://github.com/ricardosaracino/snap-copy-windows/tree/0c0a9b36579486958eb9e28d5839e31f86029e0c). These briefs describe proposed work.

Windows 2.1 supports sending and receiving. For current behavior, see [Receive files](../README.md#receive-files) and [Reverse Copy requests](../README.md#reverse-copy-requests). The file UUID handoff targets the current sender and receiver.

| Handoff                                       | Outcome                                                                             | Test |
| --------------------------------------------- | ----------------------------------------------------------------------------------- | ---- |
| [File UUIDs](file-uuids.md)                   | Match uploads, listings and received files by UUID.                                 | DB   |
| [Shared WebSockets](websockets.md)            | Keep one connection while a receive, pairing or receipt view is visible.            | WS   |
| [Reverse Copy](reverse-copy.md)               | Receive phone files into a reviewed Windows folder.                                 | RC   |
| [Live gallery](live-gallery.md)               | Display new incoming files without rebuilding the download queue.                   | LG   |
| [Snap Paste](snap-paste.md)                   | Paste files, text and screenshots into the existing selection review.               | SP   |
| [Strip metadata](strip-metadata.md)           | Strip photo metadata on a temporary copy before any outgoing preview or encryption. | SM   |
| [Transfer receipts](transfer-receipts.md)     | Separate server upload availability from a recipient’s save confirmation.           | TR   |
| [Burn after download](burn-after-download.md) | Support an explicit per-file burn policy on eligible Windows sends and saves.       | BA   |
| [Snap Copy Live](snap-copy-live.md)           | Keep an approved device available for repeated sends and incoming offers.           | PL   |
| [Snap Request](snap-request.md)               | Keep multi-contributor collection separate from a one-phone Receive session.        | SR   |

## Verification

Use the repository’s Visual Studio MSBuild workflow and applicable offline tests. Verify keyboard use, high DPI and activation with a local test package before release.

Follow the [project instructions](../AGENTS.md). Update privacy text and release notes when behaviour changes. Keep planned work out of store announcements.

# Snap Copy Windows handoffs

[Lifecycle and status definitions](../AGENTS.md#handoff-lifecycle)

Status describes the linked scope on `main`. Confirm deployment or store availability separately.

The receive screen already handles notifications and reconciles files. The additional subscription scopes and gallery extensions in the briefs remain proposed.

[Shared proposal](https://github.com/ricardosaracino/snap-copy-proposal) · [Roadmap](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/ROADMAP.md) · [All projects](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/README.md) · [Acceptance tests](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md)

The original proposals were based on [main at 0c0a9b3](https://github.com/ricardosaracino/snap-copy-windows/tree/0c0a9b36579486958eb9e28d5839e31f86029e0c). The briefs below distinguish the current Windows implementation from features still in the proposal.

Windows 2.1 includes [Reverse Copy](reverse-copy.md), receive notifications and a live file list. The [file UUID handoff](file-uuids.md) describes the API required by Windows 2.1.1.0. Pairing, transfer receipts and the features below Live gallery remain proposals.

| Handoff                                       | Status      | Outcome                                                                             | Test |
| --------------------------------------------- | ----------- | ----------------------------------------------------------------------------------- | ---- |
| [File UUIDs](file-uuids.md)                   | Implemented | Match uploads, listings and received files by UUID.                                 | DB   |
| [Shared WebSockets](websockets.md)            | Partial     | Refresh the receive list from events and recover from missed notifications.         | WS   |
| [Reverse Copy](reverse-copy.md)               | Implemented | Receive phone files into a reviewed Windows folder.                                 | RC   |
| [Live gallery](live-gallery.md)               | Partial     | Preserve unchanged rows across updates and refresh after downloads finish.          | LG   |
| [Snap Paste](snap-paste.md)                   | Planned     | Paste files, text and screenshots into the existing selection review.               | SP   |
| [Strip metadata](strip-metadata.md)           | Planned     | Strip photo metadata on a temporary copy before any outgoing preview or encryption. | SM   |
| [Sender recovery](sender-recovery.md)         | Planned     | Recover private sender status with a one-time code.                                 | RCV  |
| [Transfer receipts](transfer-receipts.md)     | Planned     | Separate server upload availability from a recipient’s save confirmation.           | TR   |
| [Burn after download](burn-after-download.md) | Planned     | Support an explicit per-file burn policy on eligible Windows sends and saves.       | BA   |
| [Snap Copy Live](snap-copy-live.md)           | Planned     | Keep an approved device available for repeated sends and incoming offers.           | PL   |
| [Snap Request](snap-request.md)               | Planned     | Keep multi-contributor collection separate from a one-phone Receive session.        | SR   |

## Verification

Use the repository’s Visual Studio MSBuild workflow and applicable offline tests. Verify keyboard use, high DPI and activation with a local test package before release.

Follow the [project instructions](../AGENTS.md). Update privacy text and release notes when behavior changes. Keep planned work out of store announcements.

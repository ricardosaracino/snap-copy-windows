# Snap Copy Windows handoffs

[Lifecycle and status definitions](../AGENTS.md#handoff-lifecycle)

Status describes the linked scope on `main`. Confirm deployment or store availability separately.

Windows uses one WebSocket implementation for receive invitations and private sender receipts. Pairing and additional gallery features remain proposals.

[Shared proposal](https://github.com/ricardosaracino/snap-copy-proposal) · [Roadmap](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/ROADMAP.md) · [All projects](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/README.md) · [Acceptance tests](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md)

The original proposals were based on [main at 0c0a9b3](https://github.com/ricardosaracino/snap-copy-windows/tree/0c0a9b36579486958eb9e28d5839e31f86029e0c). The briefs below distinguish the current Windows implementation from features still in the proposal.

Windows 2.2.0.0 adds sender receipts and per-file burn to Standard and Secure Copy. [Reverse Copy](reverse-copy.md) confirms completed saves in both modes. See the [file UUID handoff](file-uuids.md) for the required service contract.

| Handoff                                       | Status      | Outcome                                                                                                                        | Test |
| --------------------------------------------- | ----------- | ------------------------------------------------------------------------------------------------------------------------------ | ---- |
| [File UUIDs](file-uuids.md)                   | Implemented | Match uploads, listings and received files by UUID.                                                                            | DB   |
| [Shared WebSockets](websockets.md)            | Implemented | [Socket](../TransferSocket.cs) and [checks](../tests/Transfer.Tests/EventTests.cs).                                            | WS   |
| [Reverse Copy](reverse-copy.md)               | Implemented | Save phone files and confirm each original after the final rename.                                                             | RC   |
| [Live gallery](live-gallery.md)               | Partial     | Keep [rows](../ReceiveItem.cs) and footer totals in place during [downloads](../docs/download-active.png).                     | LG   |
| [Snap Paste](snap-paste.md)                   | Planned     | Paste files, text and screenshots into the existing selection review.                                                          | SP   |
| [Strip metadata](strip-metadata.md)           | Planned     | Strip photo metadata on a temporary copy before any outgoing preview or encryption.                                            | SM   |
| [Sender recovery](sender-recovery.md)         | Archived    | Keep the sender session in memory until leaving the link or closing the window.                                                | RCV  |
| [Transfer receipts](transfer-receipts.md)     | Implemented | [Sender controls and footer totals](../docs/transfer-status.png) and [session checks](../tests/Transfer.Tests/SenderTests.cs). | TR   |
| [Burn after download](burn-after-download.md) | Implemented | [Burn controls](../App.xaml), [sender edits](../Transfer.cs) and [receive checks](../tests/Transfer.Tests/ReceiveTests.cs).    | BA   |
| [Snap Copy Live](snap-copy-live.md)           | Planned     | Keep an approved device available for repeated sends and incoming offers.                                                      | PL   |
| [Snap Request](snap-request.md)               | Planned     | Keep multi-contributor collection separate from a one-phone Receive session.                                                   | SR   |

## Verification

Use the repository’s Visual Studio MSBuild workflow and applicable offline tests. Verify keyboard use, high DPI and activation with a local test package before release.

Follow the [project instructions](../AGENTS.md). Update privacy text and release notes when behavior changes. Keep planned work out of store announcements.

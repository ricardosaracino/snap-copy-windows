# Transfer receipts for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/transfer-receipts.md) · [HTTP contract](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/HTTP.md)

Separate server upload availability from a recipient’s save confirmation.

Requires revision-bound delivery claims and private sender status.

Related handoffs — [Shared WebSockets](websockets.md)

## Delivery requirements

Deliver receipts together with [burn after download](burn-after-download.md) and [sender recovery](sender-recovery.md). Inform recipients before saving. Count each file UUID once after a complete original response and a client report of successful verification, write and close. Never count a preview, browser dispatch, cancellation or failed save. A receipt cannot prove identity or viewing.

Show **Transferred** and a transferred count on the sender. Keep the status grant separate from write access. Use `receipt.changed` for private snapshot refresh and `transfer.changed` for listing refresh. Reconcile on reconnect. Keep only the file UUID, time and burn result after consumption, until transfer expiry.

## Integration points

Use `TransferApi.cs`, `Transfer.cs` and `ShareView.xaml.cs`. Keep `FinishUploads()` releasing sender credentials and obtain a dedicated read-only grant for opt-in status.

## Implementation

1. Show private receipt states per revision in the share result. Reconcile changes after a socket interruption. Distinguish download started and save confirmed from the existing upload success state.
2. On the receive side, acknowledge only after final validation, close and successful destination publication. Use idempotent retries for uncertain responses. Do not send folder paths or Windows identity.

## Acceptance

Close and reopen a result view, simulate permission failure and duplicate confirmation, and verify that clearing the sender grant does not restore write access.

**Cross-client check [TR](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md#scenarios)** — Distinguish save success, download-manager dispatch, failed decryption, interrupted write and duplicate confirmation. Only one verified client acknowledgement counts.

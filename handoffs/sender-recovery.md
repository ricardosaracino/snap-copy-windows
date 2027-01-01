# Sender recovery for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/sender-recovery.md) · [HTTP contract](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/HTTP.md)

## Active window only

The earlier proposal for a six-digit recovery code is retired. Web 2.2.0 uses a rotating recovery token for page reloads. Windows has no reload flow. The [sender](../TransferApi.cs) accepts the write and receipt grants in memory and discards the recovery token. There is no recovery URL, saved grant or restart flow.

After uploading, [the result view](../Transfer.cs) retains access to [receipts](transfer-receipts.md) and [burn settings](burn-after-download.md). Closing the view clears both grants. Minimize and restore reconnects with a fresh single-use ticket. The public download link and QR code never grant sender access.

## Verification

[Transfer tests](../tests/Transfer.Tests/Program.cs) cover both transfer modes, distinct credentials, public links, disabling further uploads and clearing status access. Before rollout, check that reopening Windows starts a new transfer and leaves the previous public link subject to its original deadlines.

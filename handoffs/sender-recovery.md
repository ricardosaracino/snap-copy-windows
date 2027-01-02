# Sender recovery for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/sender-recovery.md) · [HTTP contract](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/HTTP.md)

## Active window only

The earlier proposal for a six-digit recovery code is retired. Web 2.2.0 uses a rotating recovery token for page reloads. Windows has no reload flow. The [sender](../TransferApi.cs) accepts the write and receipt grants in memory and discards the recovery token. There is no recovery URL, saved grant or restart flow.

The [sender session](../Transfer.cs) keeps the same link, key, [receipts](transfer-receipts.md) and [burn settings](burn-after-download.md) across additional uploads. Closing the [QR dialog](../ShareView.xaml) returns to that list. Leaving the transfer or closing the window clears both grants. Restoring a minimized window reconnects with a fresh single-use ticket. The public download link and QR code never grant sender access.

## Verification

[Transfer tests](../tests/Transfer.Tests/Program.cs) cover both transfer modes, distinct credentials, public links, disabling further uploads and clearing status access. [Sender checks](../tests/Transfer.Tests/SenderTests.cs) passed for reopening uploads on the same active grant and clearing access on revocation. Before rollout, check that reopening Windows starts a new transfer and leaves the previous public link subject to its original deadlines.

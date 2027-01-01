# Shared WebSockets for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/websockets.md) · [Event protocol](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/WEBSOCKETS.md)

## Windows 2.2.0.0

[TransferControl](../TransferControl.cs) exchanges the view’s bearer credential for a one-use ticket. [TransferSocket](../TransferSocket.cs) opens a single connection with that ticket. The ten-second timeout covers connection and subscription. Once subscribed, an idle connection can remain open. The socket checks the subscription ID, event type, epoch and revision. It ignores duplicate changes and older revisions. An end event can match the latest revision.

[TransferEvents](../TransferEvents.cs) owns the active view’s subscription. It groups changes over 200 ms and cancels pending updates on disconnect. Each retry requests a fresh ticket. Delays grow from one second to a maximum of 30 seconds, subject to the server’s retry delay. A new connection starts with its own revision history.

| View                                       | Grant                 | Event             | Reconciliation                                                                   |
| ------------------------------------------ | --------------------- | ----------------- | -------------------------------------------------------------------------------- |
| [Receive invitation](../ReceiveSession.cs) | Invitation writer     | `receive.changed` | [ReceiveController](../ReceiveController.cs) checks the invitation and file list |
| [Sharing result](../SenderStatus.cs)       | Private receipt grant | `receipt.changed` | [Transfer](../Transfer.cs) reads private status and reconciles file UUIDs        |

Both views refresh on subscription and check over HTTP while disconnected. A rejected ticket triggers a status check. An expired grant ends the watch. Closing or hiding a view stops retries and invalidates queued notifications. Returning starts a fresh subscription. See [service requests](../README.md#requests-and-download-links) for the HTTP routes.

## Verification

Run `dotnet run --project tests/Transfer.Tests`. The [event tests](../tests/Transfer.Tests/EventTests.cs) exercise both scopes, invalid frames, stale end events, extended outages, coalescing and cancellation. The [receive tests](../tests/Transfer.Tests/ReceiveTests.cs) and [sender tests](../tests/Transfer.Tests/Program.cs) verify ticket requests in both copy modes.

Local verification passed with a loopback WebSocket server for both scopes, binary and malformed messages, disconnect, cancellation, a silent handshake and an idle subscribed connection. Before release, interrupt the network and switch windows against the deployed proxy.

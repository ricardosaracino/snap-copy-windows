# Shared WebSockets for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/websockets.md) · [Event protocol](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/WEBSOCKETS.md)

## Current receive subscription

[ReceiveSession](../ReceiveSession.cs) requests a one-use ticket for the open invitation. [TransferEvents](../TransferEvents.cs) subscribes with a Windows MessageWebSocket and ignores stale revisions. A snapshot or a change prompts [ReceiveController](../ReceiveController.cs) to refresh over HTTP. Only the HTTP result changes the reviewed files.

Suspending or closing the view cancels the subscription. On return, Windows checks the current list. If the connection drops, HTTP checks continue every ten seconds subject to the server’s retry delay. See [Reverse Copy requests](../README.md#reverse-copy-requests) for the endpoints.

## Proposed extension

Share a connection across receive, pairing and receipt views. Scope each subscription to its own ticket and release it when its view closes.

## Acceptance

Test duplicate events, a rejected upgrade and a late close while the user starts a fresh transfer. Retain existing HTTP progress and cancellation.

**Cross-client check [WS](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md#scenarios)** — Connect two clients, commit an upload, disconnect one client and verify recovery with an HTTP snapshot. Reject a reused ticket and an expired grant.

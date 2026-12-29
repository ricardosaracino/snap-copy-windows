# Shared WebSockets for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/websockets.md) · [Event protocol](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/WEBSOCKETS.md)

Keep one connection while a receive, pairing or receipt view is visible.

Implement the shared transport before enabling any live views.

## Integration points

Add a native transport beside `TransferApi.cs`. Use Windows MessageWebSocket with the shared JSON contract and the existing client lifecycle in `App.xaml.cs`.

## Implementation

1. Get a one-use ticket per scope. Process events off the UI thread and dispatch only merged state to the active view. Do not keep a sender grant alive for events.
2. Handle suspension, network loss and disposal. Bound reconnects and fall back to automatic HTTP checks. Reconcile once on return and ignore callbacks from closed windows or replaced transfers.

## Acceptance

Test duplicate events, a rejected upgrade and a late close while the user starts a fresh transfer. Retain existing HTTP progress and cancellation.

**Cross-client check [WS](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md#scenarios)** — Connect two clients, commit an upload, disconnect one client and verify recovery with an HTTP snapshot. Reject a reused ticket and an expired grant.

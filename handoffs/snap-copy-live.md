# Snap Copy Live for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/snap-copy-live.md) · [Event protocol](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/WEBSOCKETS.md)

Keep an approved device available for repeated sends and incoming offers.

Reuse the invitation mechanism and authenticated event connection.

Related handoffs — [Shared WebSockets](websockets.md) · [Reverse Copy](reverse-copy.md)

## Integration points

Keep pair membership separate from existing `Transfer.cs` and `ShareView.xaml.cs` lifetimes. Integrate selection through `App.xaml.cs` and the existing Explorer command.

## Implementation

1. Present the pairing QR, compare the code and require both approvals. Offer the paired device as a reviewed destination. Allocate a fresh transfer for each new selection.
2. Queue incoming offers separately from active uploads. Preserve the existing replacement confirmation for a new Explorer selection. Unlink explicitly and clear peer references on expiry.

## Acceptance

Simulate suspend and resume, simultaneous sends, multiple Explorer activations, a dropped connection and unlink during an upload. No item reaches disk automatically.

**Cross-client check [PL](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md#scenarios)** — Approve two devices once, send in both directions, reconnect one and reject a third device. Ending the session stops new offers.

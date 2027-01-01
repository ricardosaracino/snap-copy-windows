# Burn after download for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/burn-after-download.md) · [HTTP contract](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/HTTP.md)

Support an explicit per-file burn policy on eligible Windows sends and saves.

Depends on the receipt contract and server-enforced exclusive claims.

Related handoffs — [Transfer receipts](transfer-receipts.md)

## Delivery requirements

Burn defaults off. A sender can toggle **Burn all** and individual fire icons. Apply the setting before publication for queued files. Lock changes during a claim. Explain that only a confirmed save removes the server copy. Unsupported clients must decline protected originals.

After saving, use **Burning** in the pending colour and show burning and burned counts. Retry an uncertain confirmation with the same claim. Once deletion is confirmed, remove the row and preview on both sides. Keep the totals and completion summary even for an empty list. Never delete the saved destination.

## Integration points

Extend the review step, policy-aware creation in `TransferApi.cs` and the native receive queue. Keep ordinary transfers compatible.

## Implementation

1. Explain the supported-client requirement and per-file outcome before sending. Disable the option when the API cannot enforce it. Verify the save destination before claiming an original.
2. After final file placement, confirm the revision. Hold pending status for a lost response, release unsuccessful claims and remove consumed remote entries only. Never delete the local file.

## Acceptance

Test competing readers, disk full, interrupted rename, a changed destination, existing local filenames, retry after expiry and stale receipt delivery.

**Cross-client check [BA](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md#scenarios)** — Race two readers, abort one, confirm a retry and replay the old confirmation after a replacement. Only the confirmed revision becomes unavailable.

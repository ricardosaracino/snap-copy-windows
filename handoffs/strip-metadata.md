# Strip metadata for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/strip-metadata.md) · [Privacy](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/PRIVACY.md)

Strip photo metadata on a temporary copy before any outgoing preview or encryption.

Needs a shared fixture set and a tested format allowlist.

## Integration points

Connect selection review in `FileSelection.cs` and `PreviewView.xaml.cs` to preprocessing upstream of `SecureUpload.cs` and `UploadQueue.cs`.

## Implementation

1. Decode supported formats with resource limits, bake orientation into pixels, encode allowlisted metadata and verify the output. Recalculate totals and regenerate the review thumbnail from the actual outgoing file.
2. Use the same copy across retries and delete it on release. Keep originals unchanged. Prompt per unsupported or failed item before sending an original. Preserve the privacy prompt.

## Acceptance

Test read-only sources, network folders, rotated JPEGs, tagged PNGs, unsupported animation and a failed staging write. Inspect both Standard and decrypted Secure output.

**Cross-client check [SM](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md#scenarios)** — Use a rotated GPS-tagged JPEG, PNG and an unsupported file. Inspect outbound bytes and preview tags. Verify originals are intact and failures require a decision.

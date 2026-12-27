# Reverse Copy for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/reverse-copy.md) · [HTTP contract](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/HTTP.md)

Receive phone files into a reviewed Windows folder.

Depends on authorized receive scopes and the shared event channel.

Related handoffs — [Shared WebSockets](websockets.md)

## Integration points

Add Receive beside the existing selection actions in `PreviewView.xaml`. Extend `TransferApi.cs` with invitation operations, full file metadata and streamed downloads. Keep upload verification calls intact.

## Implementation

1. Open a waiting view, use a destination picker, render the send QR and check the matching code. Show incoming files and require a download action. Build Secure manifest reading, decryption and verification before enabling Secure receive.
2. Write into temporary output, reject traversal and reserved names, resolve collisions without overwriting and finalize after success. Later add Receive with Snap Copy to `ShellExtension/ShareCommand.cpp` with a validated folder activation and packaging updates.

## Acceptance

Test picker cancellation, read-only folders, duplicate filenames, Explorer activation during upload, a replaced item, low disk and an invalid key. Never auto-open an incoming file.

**Cross-client check [RC](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md#scenarios)** — Receive two phone files on the PC, reject a second claimant and verify the phone alone can write. A closed invitation cannot publish another file.

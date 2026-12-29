# Reverse Copy for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/reverse-copy.md) · [HTTP contract](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/HTTP.md)

> Windows 2.1 follows the current web app and API. See [Receive files](../README.md#receive-files) and [Reverse Copy requests](../README.md#reverse-copy-requests). The private upload link authorizes the sender directly. Downloads go directly to the Windows Downloads folder or to the folder chosen through **Receive with Snap Copy** in File Explorer. The matching code below is from the original proposal.

Receive phone files into a reviewed Windows folder.

Depends on authorized receive scopes and the shared event channel.

Related handoffs — [Shared WebSockets](websockets.md)

## Integration points

Add Receive beside the existing selection actions in `PreviewView.xaml`. Extend `TransferApi.cs` with invitation operations, full file metadata and streamed downloads. Keep upload verification calls intact.

## Implementation

1. Open a waiting view, default to Downloads unless File Explorer supplied a folder, render the send QR and check the matching code. Show incoming files and require a download action. Build Secure manifest reading, decryption and verification before enabling Secure receive.
2. Write into temporary output, reject traversal and reserved names, resolve collisions without overwriting and finalize after success. Later add Receive with Snap Copy to `ShellExtension/ShareCommand.cpp` with a validated folder activation and packaging updates.

## Acceptance

Test direct saves to Downloads, Explorer destinations, read-only folders, duplicate filenames, Explorer activation during upload, a replaced item, low disk and an invalid key. Never auto-open an incoming file.

**Cross-client check [RC](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md#scenarios)** — Receive two phone files on the PC, reject a second claimant and verify the phone alone can write. A closed invitation cannot publish another file.

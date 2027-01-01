# File UUIDs for Snap Copy Windows

[Windows handoffs](README.md) · [File contract](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/HTTP.md#file-uuids) · [API storage](https://github.com/ricardosaracino/snap-copy-api/blob/main/handoffs/sqlite-wal.md#file-uuids) · [Migration tests](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md#sqlite-wal-recovery)

**Windows 2.2.0.0 uses file UUIDs on `/api/v2`.** Public links, upload invitations and QR codes
keep the transfer UUID. The API assigns a separate `uuid` to each published file and returns
it in the upload receipt and listing. Windows requires no local database or migration step.

## Sending and availability

1. [TransferApi](../TransferApi.cs) validates the lowercase, hyphenated file UUID independently
   of `filename`. It rejects missing, malformed, empty and duplicate IDs.
2. [Transfer](../Transfer.cs) checks availability against the private sender snapshot. Only confirmed
   file UUIDs with time left on both the file and the transfer count as available.
3. [SecureUpload](../SecureUpload.cs) prepares the encrypted multipart name, original and
   optional preview before the first request. The single network retry reuses those bytes.
   The returned `filename` must match the encrypted name exactly.
4. If the first response is lost after publication, a retry can replace the upload. The
   current file UUID determines which receipt still counts.
5. [Sender deletion](../SenderStatus.cs) uses `DELETE /upload/:transferUuid/:fileUuid` with the write token.
   **Delete all** uses `DELETE /transfer/:transferUuid` to revoke the link. Both routes use the
   `/secure` prefix for Secure Copy and expect HTTP 204.

## Receiving and Reverse Copy

| Integration point                               | Windows behavior                                                                                             |
| ----------------------------------------------- | ------------------------------------------------------------------------------------------------------------ |
| [ReceiveFiles.cs](../ReceiveFiles.cs)           | Store both UUIDs and the filename separately. Recheck the reviewed file before saving.                       |
| [ReceiveController.cs](../ReceiveController.cs) | Index the reviewed UUIDs and remove expired files from both the list and the index.                          |
| [ReceiveView.xaml.cs](../ReceiveView.xaml.cs)   | Keep selection and download state on unchanged rows in the same transfer. Ignore stale callbacks.            |
| [ReceiveItem.cs](../ReceiveItem.cs)             | Display the Standard name or decrypted Secure name. Cancel queued and active previews for removed rows.      |
| [SecureDownload.cs](../SecureDownload.cs)       | Authenticate names, previews and originals with the encrypted `filename` and existing v2 encryption context. |
| [ReceiveSession.cs](../ReceiveSession.cs)       | Keep invitation links, authorization, event tickets and stop requests scoped to the transfer.                |

Windows requests `GET /download/:transferUuid/:fileUuid` and `GET /thumbnail/:transferUuid/:fileUuid`
relative to `/api/v2`, with the existing `/secure` prefix for Secure Copy. Windows checks the
display name and asks the destination folder for a unique name when saving.

A replacement receives a new file UUID, even for identical names, sizes and deadlines.
A `404` for the old UUID ends that request. The final check validates every listing entry and rejects expired files using the server clock. A local copy already saved stays intact.

## Rollout and acceptance

Before distributing the Windows update, verify that the service supports the UUID contract
in both modes. Windows never guesses a file identifier from the path or retries a Secure
request in Standard mode.

- Run the [offline transfer tests](../tests/Transfer.Tests/Program.cs) for uploads, retries,
  availability, expiry, duplicate IDs and conflicting encrypted filenames.
- The [receive tests](../tests/Transfer.Tests/ReceiveTests.cs) check exact paths, equal-size
  replacements, stale callbacks, stop receiving, interrupted downloads, missing previews and
  authentication of encrypted originals and previews.
- Run the [Windows checks](../README.md#checks). Verify both Explorer commands,
  the Share target, Standard and Secure sending to Android and Web, and receiving from Web.
  Keep packaged app testing separate from deployment.

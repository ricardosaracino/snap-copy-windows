# File UUIDs for Snap Copy Windows

[Windows handoffs](README.md) · [File contract](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/HTTP.md#file-uuids) · [API storage](https://github.com/ricardosaracino/snap-copy-api/blob/main/handoffs/sqlite-wal.md#file-uuids) · [Migration tests](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md#sqlite-wal-recovery)

**Proposed migration for sending and receiving in Windows 2.1.** Keep the transfer UUID in
public links, upload invitations and QR codes. Use the file `uuid` returned by the API for
individual uploads, listing entries, previews and downloads. The API owns SQLite and assigns
file UUIDs. No database or new installation step is required on Windows.

## Sending and availability

1. Update [TransferApi.cs](../TransferApi.cs) to read the file `uuid` in the upload response
   and in `ReadListingAsync`. Validate the canonical UUID independently of `filename`. Reject
   missing, malformed and duplicate file UUIDs. Keep existing size, expiry and token checks.
2. Use the returned UUID for `GetAvailability` and for the saved-file and expiry collections
   in [Transfer.cs](../Transfer.cs). Keep the transfer UUID separate. An expired or replaced
   upload must not count as available because a different file has the same name.
3. For Secure uploads, keep the encrypted multipart name and prepared bytes through retries.
   Check that the returned `filename` matches that exact encrypted name. The file UUID arrives
   after publication and cannot serve as the encrypted filename. Keep the manifest and
   [SecureUpload](../SecureUpload.cs) format unchanged.
4. A response lost after publication may lead to a replacement under the same stored name.
   Reconcile successful responses against the current listing by UUID. Preserve the current
   retry limit and never count a superseded UUID as a second available file.

## Receiving and Reverse Copy

| Integration point                             | Required change                                                                                                                                          |
| --------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [ReceiveFiles.cs](../ReceiveFiles.cs)         | Carry the file UUID separately from the name in `ReceivedFile`. Use the transfer UUID and file UUID in original and preview requests.                    |
| [ReceiveView.xaml.cs](../ReceiveView.xaml.cs) | Reconcile rows and selection by file UUID. Reuse an unchanged row only within the same transfer.                                                         |
| [ReceiveItem.cs](../ReceiveItem.cs)           | Derive the display name from the Standard name or the locally decrypted Secure name. Bind progress and completion to the original row.                   |
| [SecureDownload.cs](../SecureDownload.cs)     | Pass the encrypted `filename` to name and stream decryption for both previews and originals. Keep the existing v2 encryption context.                    |
| [ReceiveSession.cs](../ReceiveSession.cs)     | Preserve invitation links, transfer authorization, event tickets and stop-receiving behaviour. A file UUID never substitutes for a transfer ID or token. |

Under the selected contract use `GET /download/:transferUuid/:fileUuid` and
`GET /thumbnail/:transferUuid/:fileUuid`, with the existing `/secure` prefix for Secure Copy.
Keep safe-name checks, destination collision handling, cancellation and parallel and sequential
queue limits. Do not use the UUID as the user's saved filename.

A replacement receives a new file UUID, even for identical names, sizes and deadlines.
Discard obsolete preview work and ignore stale callbacks. An old `404` cannot redirect a save
to the replacement. A local copy already saved stays intact.

## Rollout and acceptance

Follow the [client transition](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/HTTP.md#client-transition).
Keep the existing v2 parser and requests isolated until the UUID API is available. Choose
the API contract explicitly. Never infer it from a path value or retry Secure requests in
Standard mode.

- Update [transfer fixtures](../tests/Transfer.Tests/Program.cs) to use separate transfer
  and file UUIDs. Exercise upload, retry, availability, expiry, duplicate IDs and conflicting
  encrypted filenames with the local HTTP filter.
- Extend [receive tests](../tests/Transfer.Tests/ReceiveTests.cs) for exact UUID paths, equal-size
  replacements, stale callbacks, stop receiving, interrupted downloads and missing previews.
  Verify that the original encrypted name still authenticates previews and files.
- Run the [Windows checks](../README.md#checks) when implementing. Verify both Explorer commands,
  the Share target, Standard and Secure sending to Android and Web, and receiving from Web.
  Keep packaged app testing separate from deployment.

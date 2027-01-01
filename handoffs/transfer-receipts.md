# Transfer receipts for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/transfer-receipts.md) · [HTTP contract](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/HTTP.md)

## Windows 2.2.0.0

[Ready to share](../ShareView.xaml.cs) shows uploaded, failed, transferred and burned counts in order. Only a nonzero failure count appears in red. The other totals use the standard light gray. Select [**View files**](../docs/transfer-status.png) to see the original size and local expiration below each filename in both modes. The status appears beside the flame. **Uploaded** and **Transferred** are green. **Burned** appears in red for one second before the row disappears. Changing the burn setting changes the flame color and leaves the status label in place.

The [file list](../ShareView.xaml) offers **×** for one shared copy and **Delete all** for the entire transfer. After [confirmation](../UploadPrivacy.cs), [sender requests](../SenderStatus.cs) use the write token. A successful single deletion preserves the other rows and recorded totals. **Delete all** revokes the link and clears the sender credentials. Manual deletion never counts as a burn.

[Sender status](../SenderStatus.cs) matches private confirmations to the UUIDs uploaded by this window. **Transferred** counts a file once, including when the service removed the shared copy. The result retains the totals after [burn](burn-after-download.md). A receipt indicates that a recipient client reported a download. A browser can report a save request before writing the file. A receipt cannot prove identity, viewing or a successful disk write.

[Transfer](../Transfer.cs) requests status with the receipt grant after uploading, subscribing, reconnecting and receiving notifications. The [socket](websockets.md) carries no filenames or sender credentials. The [window session](sender-recovery.md) ends on close. On [Reverse Copy](reverse-copy.md), each original GET claims the file. [ReceiveFiles](../ReceiveFiles.cs) confirms after saving and releases on failure. Previews never claim or confirm.

## Verification

[Offline checks](../tests/Transfer.Tests/Program.cs) exercise both modes, original sizes, per-file expiration changes, bearer separation, duplicate receipts, replacement UUIDs and cleanup. The deletion checks cover exact paths, refused deletes, stale rows and successful HTTP 204 responses in both modes. An invalid snapshot must leave both the displayed rows and the transfer deadline intact. [Event checks](../tests/Transfer.Tests/EventTests.cs) cover late notifications and reconnection. [Receive checks](../tests/Transfer.Tests/ReceiveTests.cs) passed for both modes, including protected saves, missing claims and cancellation.

Before rollout, pair Windows with a compatible recipient, confirm several downloads, interrupt the socket and check that the totals reconcile without disclosing the sender grant.

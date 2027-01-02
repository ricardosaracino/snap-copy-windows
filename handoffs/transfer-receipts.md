# Transfer receipts for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/transfer-receipts.md) · [HTTP contract](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/HTTP.md)

## Windows 2.2.0.0

The [sender list](../docs/transfer-status.png) shows uploaded, failed, transferred and burned counts below the main buttons. The Windows XAML preview confirmed that 35 uploads and 35 transfers fit on one line at the default width and clear the privacy link at 360 px. Only a nonzero failure count appears in red. Each row shows the original size, local expiration and status below the filename. **Uploaded** and **Transferred** are green. Confirmed burns remove the row and retain the totals. Changing the burn setting changes the flame color and leaves the status in place.

The [file list](../PreviewView.xaml) offers **×** for one shared copy and **Delete all** for the entire transfer. The [sender controls](../docs/transfer-status.png) group **Delete all** and **Burn all** above the rows. After [confirmation](../UploadPrivacy.cs), [sender requests](../SenderStatus.cs) use the write token. A successful single deletion removes the row from the totals and preserves other files. **Delete all** revokes the link and clears the sender credentials. Manual deletion never counts as a burn.

[Sender status](../SenderStatus.cs) matches private confirmations to the UUIDs uploaded by this window. **Transferred** counts a file once, including when the service removed the shared copy. The list retains the totals after [burn](burn-after-download.md). A receipt indicates that a recipient client reported a download. A browser can report a save request before writing the file. A receipt cannot prove identity, viewing or a successful disk write.

[Transfer](../Transfer.cs) requests status with the receipt grant after uploading, subscribing, reconnecting and receiving notifications. The [socket](websockets.md) carries no filenames or sender credentials. The [window session](sender-recovery.md) ends when you leave the transfer or close the window. Closing the [QR dialog](../ShareView.xaml) keeps the link and sender session open. On [Reverse Copy](reverse-copy.md), each original GET claims the file. [ReceiveFiles](../ReceiveFiles.cs) confirms after saving and releases on failure. Previews never claim or confirm.

## Verification

[Offline checks](../tests/Transfer.Tests/Program.cs) exercise both modes, original sizes, per-file expiration changes, bearer separation, duplicate receipts, replacement UUIDs and cleanup. The deletion checks cover exact paths, refused deletes, stale rows and successful HTTP 204 responses in both modes. An invalid snapshot must leave both the displayed rows and the transfer deadline intact. [Event checks](../tests/Transfer.Tests/EventTests.cs) cover late notifications and reconnection. [Receive checks](../tests/Transfer.Tests/ReceiveTests.cs) passed for both modes, including protected saves, missing claims and cancellation. [Sender session checks](../tests/Transfer.Tests/SenderTests.cs) passed for additions to an existing link, failed and successful deletions, receipt updates and link revocation in both modes.

Before rollout, pair Windows with a compatible recipient, confirm several downloads, interrupt the socket and check that the totals reconcile without disclosing the sender grant.

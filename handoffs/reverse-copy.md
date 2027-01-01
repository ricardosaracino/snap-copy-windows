# Reverse Copy for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/reverse-copy.md) · [HTTP contract](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/HTTP.md)

## Windows flow

1. Start from the [transfer menu](../TransferHeader.xaml) or choose **Receive with Snap Copy** on a folder or its background. The [Explorer command](../ShellExtension/ShareCommand.cpp) opens Standard Copy with that folder as the destination. Starting from the app uses [Windows Downloads](../DownloadDestination.cs) after a one-time folder grant.
2. [ReceiveSession](../ReceiveSession.cs) creates a private invitation. The sender scans the QR code or opens the link. The link authorizes uploads directly. For Secure Copy, the sender shares the key separately and the recipient enters it on Windows.
3. [ReceiveController](../ReceiveController.cs) refreshes the file list on [notifications](websockets.md). The recipient reviews each file and chooses a download action. See [Receive files](../README.md#receive-files) for controls and [Reverse Copy requests](../README.md#reverse-copy-requests) for routes and credentials.
4. [ReceiveFiles](../ReceiveFiles.cs) writes to a temporary file in the destination. It validates names, checks the [file UUID](file-uuids.md), metadata and expiry again, and gives the completed file a unique name. [SecureDownload](../SecureDownload.cs) verifies encrypted filenames, previews and file contents. The app never opens a received file automatically.
5. Windows confirms the claim only after the final rename. It releases the claim on a failed or cancelled save. A confirmed burn removes the remote row after a brief red status and keeps the saved total. See [transfer receipts](transfer-receipts.md) and [burn after download](burn-after-download.md).

## Acceptance

The [receive tests](../tests/Transfer.Tests/ReceiveTests.cs) passed for both modes, including claim handling and changed burn settings. Cover replacements, expired files, duplicate names, failed writes, interruption and an invalid key. In a packaged app, check the first Downloads grant, an Explorer destination, a read-only folder and activation during a transfer.

**Cross-client check [RC](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/TESTING.md#scenarios)** — Send two photos from a phone. Save one, close the invitation and verify the phone can no longer add files. Check that the saved photo remains in the selected folder.

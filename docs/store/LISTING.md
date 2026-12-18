# Snap Copy for Windows

English (United States) listing for [Snap Copy in Microsoft Store](https://apps.microsoft.com/detail/9N5R51NHG5RN). Copy each field as plain text.

## Short description

Send files from your PC to your phone with a QR code.

## Description

Open Snap Copy and drop files into the window or select Choose files. You can also right-click files in File Explorer and choose Share with Snap Copy. Review the list, add or remove files, then select Upload. Keep the window open while the files upload. Scan the QR code with your phone or copy the download link for another device. Select Done to close the window. No account is required.

Watch the progress of the whole transfer and see which file is uploading. Snap Copy retries each failed file once. If only some files upload, you can download those files and try the others again separately.

Snap Copy uses an online service at snapcopy.cc and requires an internet connection. Anyone with the link or QR code can see filenames and available image previews and download the files. Share the link only with people you trust. The service schedules cleanup after about an hour. Timing can vary, so keep a copy of your files.

## What's new in 1.2.4

- Build a selection from Start or File Explorer and review it before every upload.
- Files upload in order of last modification, oldest first.
- Progress reflects confirmed uploads and reaches 100% only when every file succeeds.
- The window keeps its size as the upload finishes and the QR code appears.
- The new privacy link goes straight to the policy. You'll be asked to review the updated notice before uploading again.

## Features

- Drag files into Snap Copy, browse for files, or share them from File Explorer or Windows Share.
- Review filenames, sizes and thumbnails before uploading.
- Send multiple files with one QR code or link.
- Track upload progress and see which files need another try.
- Reset your upload choice in Privacy & sharing.

## Listing details

| Field              | Value                                                                                                                   |
| ------------------ | ----------------------------------------------------------------------------------------------------------------------- |
| Name and publisher | Snap Copy                                                                                                               |
| Category           | Utilities & tools                                                                                                       |
| Keywords           | file sharing, file transfer, QR code, send to phone, download link, File Explorer, Windows Share                        |
| Website            | https://snapcopy.cc/                                                                                                    |
| Privacy policy     | https://snapcopy.cc/privacy-policy                                                                                      |
| Support            | [support@snapcopy.cc](mailto:support@snapcopy.cc)                                                                       |
| Issue tracker      | https://github.com/ricardosaracino/snap-copy-windows/issues                                                             |
| Copyright          | © 2026 Ricardo Saracino                                                                                                 |
| Requirements       | x64 Windows 10 build 17763 or later, including Windows 11. Internet access required.                                    |
| Desktop screenshot | `Desktop.png` (1536 × 864)                                                                                              |
| Caption            | Follow the upload, then scan the QR code or copy the link. The two windows show successive stages of a sample transfer. |
| App tile           | `AppTile.png` (300 × 300)                                                                                               |

## Notes for certification

Launch Snap Copy from Start. No sign-in is required. Use two small, non-sensitive files with different names. Drag one into the window. Right-click the second in Explorer and choose Share with Snap Copy. Remove a file and use Choose files to add it again. Select Upload. On first use, cancel the notice to verify the selection stays in place. Select Upload again, accept the notice and keep the window open. Scan the QR code or open the copied link to confirm both files are available. Select Done and verify the window closes. Repeat using Share in File Explorer and choose Snap Copy. This separate preview allows removal before uploading and closes with Done after the transfer. To show the notice again, open Privacy & sharing on the file selection screen and select Ask before uploading again.

## Restricted capability justification

Snap Copy uses runFullTrust to register an x64 IExplorerCommand DLL with packaged COM. Windows hosts the command in a COM surrogate. The command checks shell attributes and passes the selected files to the UWP app through Windows file activation. It never opens file contents or accesses the network. The UWP app uploads over HTTPS after the user approves sharing. Snap Copy requires neither administrator privileges nor broad file system access.

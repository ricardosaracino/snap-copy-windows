# Snap Copy for Windows

English (United States) listing for [Snap Copy in Microsoft Store](https://apps.microsoft.com/detail/9N5R51NHG5RN). Copy each field as plain text.

## Short description

Send files from File Explorer to your phone with a QR code.

## Description

Right-click one or more files in File Explorer and choose Share with Snap Copy. Keep the window open while the files upload, then scan the QR code with your phone. You can also copy a download link and open it on another device. No account is required.

Watch the progress of the whole transfer and see which file is uploading. Snap Copy retries each failed file once. If only some files upload, you can download those files and try the others again separately.

Snap Copy uses an online service at snapcopy.cc and requires an internet connection. Anyone with the link or QR code can see filenames and available image previews and download the files. Share the link only with people you trust. The service schedules cleanup after about an hour. Timing can vary, so keep a copy of your files.

## What's new in 1.2.4

- Files upload in order of last modification, oldest first.
- Progress reflects confirmed uploads and reaches 100% only when every file succeeds.
- The window keeps its size as the upload finishes and the QR code appears.
- The new privacy link goes straight to the policy. You'll be asked to review the updated notice before uploading again.

## Features

- Start a transfer from the File Explorer menu or Windows Share.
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

Launch Snap Copy from Start to see instructions and the privacy controls. No sign-in is required. Test with two small, non-sensitive files with different names. Right-click the files in Explorer and choose Share with Snap Copy. On first use, choose Cancel to verify that no files are sent. Repeat, choose Upload files and keep the window open. Scan the QR code or open the copied link in a browser and confirm both files are available. Select Done. Repeat using Share in File Explorer and choose Snap Copy. To show the notice again, select Privacy & sharing, then Ask before uploading again.

## Restricted capability justification

Snap Copy uses runFullTrust to register an x64 IExplorerCommand DLL with packaged COM. Windows hosts the command in a COM surrogate. The command checks shell attributes and passes the selected files to the UWP app through Windows file activation. It never opens file contents or accesses the network. The UWP app uploads over HTTPS after the user approves sharing. Snap Copy requires neither administrator privileges nor broad file system access.

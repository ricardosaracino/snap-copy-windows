# Snap Copy for Windows and your privacy

The [Snap Copy privacy policy](https://snapcopy.cc/privacy-policy) describes the online service, support requests and service providers. This page explains what happens when you share files from Windows.

## Before you upload

Windows gives Snap Copy access to the files you choose in the app, File Explorer or Windows Share. The Explorer command checks whether the selection contains files. The app reads names, sizes, modification times and thumbnails to show your selection. Removing an item from the preview leaves the original on disk.

Every transfer waits for **Upload**. The first time you share, review the upload notice. **Cancel** returns to the selection without sending files. The app remembers your approval in its local settings and asks again if the notice changes. Choose **Privacy & sharing → Ask before uploading again** to reset this choice for future transfers.

## Who can access shared files

Snap Copy sends the selected files, names, sizes and a new sharing identifier to `snapcopy.cc` over HTTPS. A failed transfer can send a file a second time. The service can read the files and generates previews for supported images. Transfers do not use end-to-end encryption.

The app creates the QR code locally. **Copy link** puts the download address on your Windows clipboard. Anyone with the link or QR code can view filenames, see available previews and download the files while they are available. Share links and screenshots only with intended recipients.

## How long files stay available

The service schedules files and previews for cleanup after about an hour. Timing varies and files can disappear sooner. Keep your originals. Closing Snap Copy or resetting your approval leaves existing uploads on the server. The Windows app has no remote delete button. Cleanup cannot recall copies that recipients have saved.

## Contact

No account is required. The Windows client includes no advertising or analytics SDKs. Send privacy questions to [support@snapcopy.cc](mailto:support@snapcopy.cc). Keep private links and file contents out of public issues.

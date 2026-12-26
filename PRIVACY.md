# Snap Copy for Windows privacy policy

Last updated December 25, 2026

This policy covers Snap Copy for Windows 2.0 from the Microsoft Store and its connection to [snapcopy.cc](https://snapcopy.cc). You can share files without an account. The Windows app includes no advertising or analytics SDKs.

**Selecting files keeps them on your PC until you choose to share.** Standard Copy lets anyone with the link read the files. Secure Copy also requires a key that you share separately.

## Before you upload

On startup, Snap Copy connects to `snapcopy.cc` over HTTPS to check upload limits and how long files stay available. The service and its network providers can see your IP address. This request includes no files, filenames or encryption key.

Snap Copy accesses the files you select in the app, drop into the window or share through File Explorer or Windows Share. The Explorer menu checks only file attributes. The app reads names, sizes, modification times and thumbnails to sort and preview your selection. It uses modification times locally for sorting. Removing a file from the list leaves the original on your PC.

You choose **Standard Share** or **Secure Share** for each transfer. The first time, the app shows an upload notice. Select **Upload** to proceed or **Cancel** to return to your selection without sending files. Once you approve the notice, choosing a share button starts the next transfer without a second prompt.

## How to reset upload approval

Snap Copy saves the version of the notice you approved in local settings on this device. This approval covers both modes. The app asks again if the notice version changes.

1. Select **Private by Design** at the bottom left of the start or review screen.
2. In **Privacy & sharing**, select **Ask before uploading again**. Snap Copy clears your saved approval and closes the dialog. If the link is absent, the app will already ask before the next upload.

Selecting **Close** keeps your current setting. Resetting approval leaves existing uploads in place. See [both screens in the Windows guide](https://github.com/ricardosaracino/snap-copy-windows#privacy-and-upload-approval).

## Who can access shared files

The app sends files to `snapcopy.cc` over HTTPS for temporary storage and delivery. In both modes, the service sees the transfer identifier, request times, file count, stored sizes, expiration times and which files have previews.

| Sharing mode                | What the service receives                                                                                                                                  | Access with the link or QR code                                                          |
| --------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------- |
| **Standard Copy** (default) | Original files and filenames. The service can read them and generate image previews.                                                                       | Anyone with the link can see filenames and previews and download the files.              |
| **Secure Copy**             | Your PC encrypts files, filenames and supported image previews before upload. The service also receives encryption settings and an encrypted transfer key. | Anyone with the link can download encrypted data. Reading it requires your separate key. |

Both modes preserve information inside files, such as photo locations or document authors. Recipients can read that information when they open the file.

Snap Copy generates the QR code on your PC. Scanning it opens the same address as **Copy Link**. Treat a screenshot of the QR code like a copy of the link.

The link and QR code contain neither your Secure Copy key nor the sender token that authorizes uploads. The app holds that token in memory while uploading and releases it before checking which files are available to download.

## Your key and clipboard

Enter a strong, unique key or use **Generate Passphrase** to choose six random words from a list bundled with the app. Generation happens on your PC. The app clears both key fields when you leave the key screen and does not send the key you enter or generate to the service. Save it securely and share it separately from the download link. Snap Copy cannot recover it.

While the key screen is open, Snap Copy asks Windows to block capture of its window, including generated passphrases and revealed keys. Some capture tools may ignore this setting. The app restores the previous capture setting when you return to your files.

- When a key is visible, **Copy key**, **Ctrl+C** and **Ctrl+Insert** copy the entire key. Snap Copy asks Windows to exclude it from clipboard history and sync. Leaving the key screen does not clear the clipboard. Other apps can still read its current contents.
- **Copy Link** replaces the clipboard contents, so save your key first. Your usual Windows clipboard history and sync settings apply to the link.

## How long files stay available

Each file expires separately, normally one hour after it finishes uploading. The upload notice shows the current retention period when available. Adding or downloading files does not extend earlier deadlines. A download already in progress can finish after expiry. Server cleanup can take longer. Keep your originals.

**Cancel Upload** pauses the transfer. **Continue** resumes with the first unconfirmed file. A retry can send a file again. **Close** exits the app. Files may already be on the server even if you never saw a link.

If you use **Share with Snap Copy** again while an upload or its result is open, **Cancel** keeps the current transfer. **Continue** stops any unfinished upload and opens a new selection for review. The new files stay on your PC until you choose to share. The next transfer gets a separate link. Anyone with the previous link can still access available files under the same conditions as before.

You cannot delete uploads through the Windows app. Selecting **Done**, closing the app, starting another transfer or resetting approval leaves files the server already received in place. Expiration cannot remove copies that recipients already saved.

Secure Copy writes one encrypted file at a time to temporary storage on your PC. The app tries to remove each copy after use. Interruptions or cleanup failures can leave encrypted copies behind.

## Contact

The [Snap Copy service privacy policy](https://snapcopy.cc/privacy-policy) covers service providers, browser data and support messages. For privacy questions or requests, email [support@snapcopy.cc](mailto:support@snapcopy.cc). Keep private links, keys and file contents out of public issues.

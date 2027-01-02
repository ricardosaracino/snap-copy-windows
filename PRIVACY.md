# Snap Copy for Windows Privacy Policy

Last updated: 2027-01-01

This policy covers Snap Copy for Windows 2.2 from the Microsoft Store and its connection to [snapcopy.cc](https://snapcopy.cc). You can share files without an account. The Windows app includes no advertising or analytics SDKs.

**After approval, files you add upload automatically.** Later additions go to the same link while the transfer is open. Anyone with the Standard Copy link can read the files. Secure Copy also requires the key you share separately.

## Before you upload

On startup, Snap Copy connects to `snapcopy.cc` over HTTPS to check upload limits and how long files stay available. The service and its network providers can see your IP address. This request includes no files, filenames or encryption key.

Snap Copy accesses the files you select in the app, drop into the window or share through File Explorer or Windows Share. The Explorer menu checks only file attributes. The app reads names, sizes, modification times and thumbnails to sort the list and show previews. It uses modification times locally for sorting. Removing a file from the list leaves the original on your PC.

Choose a mode before adding files. File Explorer and Windows Share offer a mode choice when starting a new transfer. Snap Copy asks for approval before your first automatic upload, even if you previously approved manual uploads. Select **Upload** to send these files and allow future automatic uploads. **Cancel** discards the new batch without uploading it.

**Standard share** and **Secure share** open a dialog with the QR code and download link. Files can already be available before you open the dialog. **Close** returns to the same sender list. To send to a different person, select the **Snap Copy** logo and confirm before adding files.

## How to reset upload approval

Snap Copy saves the version of the notice you approved in local settings on this device. This approval covers both modes. The app asks again if the notice version changes.

1. Select **Private by Design** inside the card at the bottom right of the start screen or file list.
2. In **Privacy & sharing**, select **Ask before uploading again**. Snap Copy clears your saved approval and closes the dialog. If the link is absent, the app will already ask before the next upload.

Selecting **Close** keeps your current setting. Resetting approval leaves existing uploads in place. See [both screens in the Windows guide](https://github.com/ricardosaracino/snap-copy-windows#privacy-and-upload-approval).

## Who can access shared files

The app sends files to `snapcopy.cc` over HTTPS for temporary storage and delivery. In both modes, the service sees the transfer identifier, request times, file count, stored sizes, expiration times and which files have previews.

| Sharing mode                | What the service receives                                                                                                                                  | Access with the link or QR code                                                          |
| --------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------- |
| **Standard Copy** (default) | Original files and filenames. The service can read them and generate image previews.                                                                       | Anyone with the link can see filenames and previews and download the files.              |
| **Secure Copy**             | Your PC encrypts files, filenames and supported image previews before upload. The service also receives encryption settings and an encrypted transfer key. | Anyone with the link can download encrypted data. Reading it requires your separate key. |

Both modes preserve information inside files, such as photo locations or document authors. Recipients can read that information when they open the file.

Snap Copy generates the QR code on your PC. Scanning it opens the same address as **Copy link**. Treat a screenshot of the QR code like a copy of the link.

The download link and QR code exclude your Secure Copy key and private sender credentials. The open window uses a write token for uploads, burn settings and deletion, and a separate token for receipts. It keeps these credentials and the Secure Copy transfer key in memory so you can add files to the same link. Leaving the transfer clears them. Windows does not save a recovery link.

## Transfer receipts and burn after download

The service records a file identifier, confirmation time and whether it removed the shared copy. Windows requests private status over HTTPS and uses one-use WebSocket tickets to learn when to check again. The sender sees which files transferred, without a recipient name or destination path. A receipt cannot prove that anyone opened the file. A browser can confirm a download request before it saves the file.

Burn is off by default. When you enable it, the service removes that shared file after the first confirmed download. A blocked or canceled browser save can still consume the copy. Burn leaves your original and any copies already saved on other devices intact.

## When you receive files

Choose **Receive with Standard Copy** or **Receive with Secure Copy** in the header menu to request a private upload invitation. In File Explorer, **Receive with Snap Copy** starts Standard Copy for the folder you clicked. The QR code and copied link include a temporary credential after the `#`. **Anyone with the invitation can add, replace or delete files, change burn settings for eligible files, check receipts and end the session.** Share it only with the intended sender. For Secure Copy, get the key from the sender separately and enter it on your PC.

Windows confirms each download after verifying the file and saving it under its final name. This lets the sender see which files transferred. An orange flame means the service removes its copy after confirmation.

Snap Copy saves only the files you choose to download. When you start in the app, select the Windows Downloads folder once to give Snap Copy access. Windows remembers this permission for both receive modes. Files go directly into Downloads. Snap Copy asks again if the folder changes or access is lost. Starting from File Explorer gives Snap Copy access to the folder you chose. That folder stays selected if you switch receive modes.

Windows sends the credential over HTTPS to check or close the invitation and request a single-use ticket. The app uses this ticket over a secure WebSocket for change notifications. It checks the file list and fetches available previews over HTTPS. Requests for file lists, encryption settings, previews and file contents use the transfer identifier without the upload credential. The service sees which files and previews you request. Secure Copy decrypts names, previews and files on your PC.

The app writes each download to a temporary `.part` file in the destination folder and renames it after verification. Existing files stay intact. Temporary files can contain readable data, including decrypted Secure Copy content. Snap Copy tries to remove incomplete downloads. An interruption or cleanup failure can leave a partial file behind. Check who can access that folder and review its backup and sync settings.

The invitation expires within ten minutes. To close it early, select the **Snap Copy** logo or press **Esc** after saving your files. On the waiting or key screen you can also select **Cancel**. Snap Copy asks for confirmation before leaving the key screen or a list with unsaved files. Closing the window or losing your connection can leave the invitation active until it expires. Closing an invitation leaves uploaded files available until their individual deadlines. After you unlock Secure Copy, names and previews remain visible in the file list. Leaving the receive screen releases the key. Files saved to disk remain readable.

## Your key and clipboard

Enter a strong, unique key or use **Generate passphrase** to choose six random words from a list bundled with the app. Generation happens on your PC. The app clears both key fields when you leave the key screen and does not send the key you enter or generate to the service. Save it securely and share it separately from the download link. Snap Copy cannot recover it.

While a private invitation or key entry screen is open, Snap Copy asks Windows to block capture of its window. Some capture tools may ignore this setting. The app restores the previous capture setting when you leave these screens.

- When a key is visible, **Copy key**, **Ctrl+C** and **Ctrl+Insert** copy the entire key. Snap Copy asks Windows to exclude it from clipboard history and sync. Leaving the key screen does not clear the clipboard. Other apps can still read its current contents.
- **Copy link** replaces the clipboard contents, so save your key first. Your usual Windows clipboard history and sync settings apply to download links. For a private upload invitation, Snap Copy asks Windows to exclude the link from history and sync. Other apps can still read the current clipboard until you replace or clear it.

## How long files stay available

Each file expires separately, normally one hour after it finishes uploading. The upload notice shows the current retention period when available. Adding or downloading files does not extend earlier deadlines. Windows checks that each file is still listed and unchanged before saving it. Server cleanup can take longer. Keep your originals.

**Pause** interrupts the current file. **Resume** in the sender list restarts that file and skips files the server already confirmed. A retry can send an unconfirmed file again.

**Cancel** opens a confirmation. A running upload continues while the dialog is open. A paused upload stays paused. **Continue** dismisses the confirmation. **Stop upload** stops unfinished uploads. Files already uploaded remain available through the same link.

Using **Share with Snap Copy** in File Explorer adds files to the open sender session. Using **Receive with Snap Copy** asks before leaving it. **Cancel** keeps the transfer open. **Continue** stops unfinished uploads and starts receiving in the chosen folder. Anyone with the previous link can still access available files under the same conditions as before.

In the sender list, select **×** to delete one uploaded file and its previews from Snap Copy. **Delete all** removes the transfer, including its receipts, and revokes the link. Both actions ask for confirmation. Neither affects files on your PC or copies recipients have already saved.

A sender with an active receive invitation can remove files through the website. Closing the app, starting another transfer or resetting approval leaves existing uploads in place.

Secure Copy writes one encrypted file at a time to temporary storage on your PC. The app tries to remove each copy after use. Interruptions or cleanup failures can leave encrypted copies behind.

## Contact

The [Snap Copy service privacy policy](https://snapcopy.cc/privacy-policy) covers service providers, browser data and support messages. For privacy questions or requests, email [support@snapcopy.cc](mailto:support@snapcopy.cc). Keep private links, keys and file contents out of public issues.

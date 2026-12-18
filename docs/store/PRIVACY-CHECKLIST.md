# Windows privacy review

Use [the Snap Copy privacy policy](https://snapcopy.cc/privacy-policy) in Partner Center, `AppSettings.json` and both Store configurations. The policy returned HTTP 200 on December 17, 2026, and displayed a December 4, 2026 revision date. The Windows client links directly to that page from the upload notice and **Privacy & sharing**.

## What the Windows client does

- Windows gives the app access to files selected through the picker, drag-and-drop, File Explorer or Windows Share. The Explorer command checks shell attributes before exposing the command. The app requests no broad file system access.
- [PreviewView.xaml.cs](../../PreviewView.xaml.cs) requests file metadata and thumbnails from Windows. Every transfer waits for **Upload**. Removing files from the list leaves the originals on disk.
- [UploadPrivacy.cs](../../UploadPrivacy.cs) requires approval before sending files. Cancel returns to the preview without sending files. Approval saves a disclosure version in local app settings. Version 2 asks users who accepted version 1 to review the revised notice before their next transfer.
- [App.xaml.cs](../../App.xaml.cs) sends each selected file with its original name over HTTPS to `https://snapcopy.cc/api/upload/{group}`. A new random identifier groups each selection. A failed file may be sent a second time.
- The app generates the QR code locally. Choosing **Copy link** writes the link to the Windows clipboard. Treat copied links and screenshots of QR codes as access to the shared files.
- **Ask before uploading again** clears the remembered approval for future transfers. It leaves active transfers and existing uploads alone. The Windows app has no server-side delete control.
- The Windows client contains no advertising or analytics SDKs. Browser and support form behavior is described separately in the service policy.

## What the published service policy says

The service receives file data, names, sizes and the sharing identifier. It can process the files and generate previews of supported images. Recipients who have the link can view the listing and previews and download the files. The service does not offer end-to-end encryption.

Cleanup of files and previews is scheduled after roughly an hour. Actual availability varies. Closing the app leaves existing uploads on the server, and cleanup cannot recall recipients' copies. The website's session controls are separate from the Windows app.

The policy identifies DigitalOcean for hosting, Cloudflare for traffic delivery and protection, and Mailtrap for support email. It describes connection metadata and security cookies. Direct privacy questions or requests to [support@snapcopy.cc](mailto:support@snapcopy.cc). Never post private links or files in a public issue.

## Before publishing an update

1. Check that the live page opens without signing in, that the contact still works and that the operator confirms the policy reflects actual hosting, retention, deletion, security and data sharing practices.
2. Compare the client notice, Store description and Partner Center privacy answers with those practices. Review the [Microsoft Store personal information requirements](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies#105-personal-information).
3. If disclosure or data use changes materially, increase `ConsentVersion`. Test an upgrade with prior approval, cancellation, subsequent approval and reset through both entry points.
4. Use sample data in public screenshots and check every visible link and QR code. Keep private file contents, real transfers and user identifiers out of public materials.

The build checks the URL and packaged settings. It cannot establish server behavior or certify compliance.

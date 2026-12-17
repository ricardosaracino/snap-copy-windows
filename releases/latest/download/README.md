# Snap Copy for Windows

Share files from Windows File Explorer to your phone using a QR code or download link.

This folder contains the x64 installer and a ZIP containing all required runtimes. Windows App Installer displays the package version and publisher when you open the MSIX.

You can double-click **SnapCopyExplorer-x64.msix** if Windows already trusts its signing certificate and the required runtimes are installed. Otherwise, use the ZIP and follow the steps below.

## Requirements

- Windows 10 version 1809 (build 17763) or later, or Windows 11, on x64.
- An internet connection for uploading and downloading files.
- A signed package whose publisher Windows trusts. Developer Mode does not replace signing for this installer.
- Your organization must allow sideloaded applications.

Visual Studio and developer tools are not required. The ZIP includes the x64 Release runtimes in `Dependencies/x64`.

## Self-signed test builds

Follow this section when `SnapCopyExplorer.cer` is included. Such builds require manual certificate trust. Only continue if you trust Snap Copy and obtained the bundle from its publisher. The certificate contains the public key only; it cannot be used to sign other builds.

1. Open **PowerShell as Administrator** in the extracted bundle folder.
2. Check the certificate details and file hash. The certificate thumbprint must match the MSIX signer's thumbprint. Compare the SHA-256 hash with `SHA256SUMS.txt` and the values supplied by the publisher:

   ```powershell
   Get-PfxCertificate -FilePath .\SnapCopyExplorer.cer |
       Format-List Subject, Thumbprint, NotAfter
   (Get-AuthenticodeSignature -LiteralPath .\SnapCopyExplorer-x64.msix).SignerCertificate |
       Format-List Subject, Thumbprint
   Get-FileHash -LiteralPath .\SnapCopyExplorer.cer -Algorithm SHA256
   ```

3. Trust this specific signing certificate in **Trusted People**:

   ```powershell
   Import-Certificate -FilePath .\SnapCopyExplorer.cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople
   ```

4. Close the administrator shell. Follow the installation steps below in a normal PowerShell window for the Windows user who will run the app.

This trust applies to all users of the PC. It does not disable Windows signature checks. To remove it later, open **Manage computer certificates**, select **Trusted People → Certificates**, and remove the certificate with the thumbprint you verified above.

## Install a signed build

Windows requires a signed package. If Windows reports that the package is unsigned, obtain a signed installer from the publisher before continuing.

1. Download `SnapCopyExplorer-x64.zip` and extract it to a folder. If you cloned the repository, extract the ZIP in this directory first; the runtimes are distributed inside it.
2. Open PowerShell in that extracted folder and run:

   ```powershell
   $runtimes = @(Get-ChildItem -LiteralPath .\Dependencies\x64 -File | Where-Object {
       $_.Extension -in @('.appx', '.msix')
   } | Select-Object -ExpandProperty FullName)
   Add-AppxPackage -Path .\SnapCopyExplorer-x64.msix -DependencyPath $runtimes
   ```

3. Open Snap Copy from Start, or right-click a file and choose **Share with Snap Copy**.

If the runtimes are already installed, double-clicking the signed `.msix` is also supported through Windows App Installer. Use the ZIP for a PC that does not already have the required runtimes.

The installer registers the app, its Explorer command, and its Windows Share target for the current user. It does not install a service or require Visual Studio. The normal install does not require an elevated PowerShell.

## Use Snap Copy

1. Select files in Explorer and choose **Share with Snap Copy**, or **Share → Snap Copy**.
2. On first use, review the upload disclosure and choose **Upload files**.
3. Keep the window open during the transfer. Files upload from oldest to newest by last-modified time; matching timestamps keep their selection order.
4. Scan the QR code or choose **Copy link** to download the uploaded files on another device.
5. Choose **Done** when finished.

Select individual files rather than folders. Filenames in a selection must be unique. Files are sent to `snapcopy.cc`; anyone with the download link or QR code can access them. The app's **Privacy & sharing** link explains the transfer and lets you reset the remembered upload choice.

## Updates and removal

Install a newer signed package with the same package name and publisher to update it. Keep the publisher identity stable across releases. A development build may have a higher local revision than this installer; Windows will reject a downgrade. Remove that development installation through **Settings → Apps → Installed apps** before installing an older version if you no longer need its local settings.

Uninstall **Snap Copy** through **Settings → Apps → Installed apps**. Uninstalling or closing the app does not delete files already uploaded to the service.

## Troubleshooting

- **Publisher cannot be verified:** obtain a correctly signed release. Do not disable signature checks. A self-signed test package requires explicitly trusting the developer's certificate and is not equivalent to a publicly trusted release.
- **Missing framework/runtime:** install from the full ZIP using the PowerShell command above.
- **A newer version is already installed:** use a newer package or remove the development installation first.
- **Explorer command is missing:** open a fresh Explorer window and context menu. On Windows 10, use the classic menu; Windows Share is also available.

Optional checksums for the extracted installation files are in `SHA256SUMS.txt` inside the ZIP. The ZIP's checksum is in `SnapCopyExplorer-x64.zip.sha256` beside the download. Windows does not require these checksum files for installation.

Source and issues: [snap-copy-windows](https://github.com/ricardosaracino/snap-copy-windows). MIT license: see `LICENSE`; dependency notices are included inside the MSIX package.

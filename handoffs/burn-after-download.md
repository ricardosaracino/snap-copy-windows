# Burn after download for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/burn-after-download.md) · [HTTP contract](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/HTTP.md)

## Windows 2.2.0.0

[Review](../PreviewView.xaml) starts each file with burn off. Select a file’s flame or the [**Burn all** toggle](../App.xaml) at the top right of the list to remove shared copies on the first confirmed download. Each flame is gray when off and orange when on. The bulk flame turns orange when all eligible files are marked. Select it again to turn burn off. The [uploader](../TransferApi.cs) includes `X-Snap-Copy-Burn: 1` on protected originals in either mode, including retries. It verifies that the upload response agrees.

On the [sharing result](../ShareView.xaml), **View files** shows each setting. [Transfer](../Transfer.cs) queues changes and refreshes the private snapshot. After confirmation, the burn setting is locked. The sender can still delete an available shared copy with **×**. The service can refuse edits during a claim. Confirmed burns remove the row, retain totals and never delete a local file. A missing listing entry alone cannot prove a burn.

A recipient browser may confirm before saving to disk. A canceled browser save can therefore consume a file. The [Windows receiver](../ReceiveFiles.cs) confirms after writing, verifying and renaming the file. The orange flame marks a protected file. If the policy changes during a save, Windows releases the claim so the recipient can review the new setting.

## Verification

[Transfer checks](../tests/Transfer.Tests/Program.cs) cover protected retries, policy updates, claim conflicts, duplicate confirmations and locked rows. [Reverse Copy checks](../tests/Transfer.Tests/ReceiveTests.cs) passed for protected originals, policy changes and cancellation. Before release, test two competing recipients against the updated service and check the final totals in both modes.

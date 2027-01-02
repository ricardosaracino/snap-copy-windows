# Burn after download for Windows

[Project handoffs](README.md) · [Shared feature brief](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/handoffs/burn-after-download.md) · [HTTP contract](https://github.com/ricardosaracino/snap-copy-proposal/blob/main/HTTP.md)

## Windows 2.2.0.0

The [sender list](../PreviewView.xaml) starts each file with burn off. Select a file’s flame or the [**Burn all** toggle](../App.xaml) at the top right of the list to remove shared copies on the first confirmed download. Each file’s flame is gray when off and orange when on. The **Burn all** flame stays fuchsia. When all eligible files are marked, select **Burn all** again to turn burn off. The [uploader](../TransferApi.cs) includes `X-Snap-Copy-Burn: 1` on protected originals in either mode, including retries. It verifies that the upload response agrees.

[Transfer](../Transfer.cs) applies queued changes between files and while paused, then refreshes the private snapshot in the same list. After confirmation, the burn setting is locked. The sender can still delete an available shared copy with **×**. The service can refuse edits during a claim. Confirmed burns remove the row, retain totals and never delete a local file. A missing listing entry alone cannot prove a burn.

A recipient browser may confirm before saving to disk. A canceled browser save can therefore consume a file. The [Windows receiver](../ReceiveFiles.cs) confirms after writing, verifying and renaming the file. The orange flame marks a protected file. If the policy changes during a save, Windows releases the claim so the recipient can review the new setting.

## Verification

[Transfer checks](../tests/Transfer.Tests/Program.cs) cover protected retries, policy updates, claim conflicts, duplicate confirmations and locked rows. [Sender checks](../tests/Transfer.Tests/SenderTests.cs) passed for bulk updates and changes while paused. [Reverse Copy checks](../tests/Transfer.Tests/ReceiveTests.cs) passed for protected originals, policy changes and cancellation. Before release, test two competing recipients against the updated service and check the final totals in both modes.

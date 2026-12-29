using System.Collections.Specialized;
using SnapCopy;

Check(SelectedFile<string>.FormatSize(0) == "0 B" &&
        SelectedFile<string>.FormatSize(1023) == "1023 B" &&
        SelectedFile<string>.FormatSize(1024) == "1 KB" &&
        SelectedFile<string>.FormatSize(1 << 20) == "1 MB" &&
        SelectedFile<string>.FormatSize(1L << 30) == "1 GB" &&
        SelectedFile<string>.FormatSize(1L << 33) == "8 GB",
    "Preview sizes use the right unit at each boundary and for multi-gigabyte files.");

// The list spans the panel between its borders. The text starts after both insets, the thumbnail and its gap.
const int listWidth = 500 - 2;
const int textLeft = 12 + 12 + 64 + 20;
var topCard = PreviewPlacement.ForRow(listWidth, 488, 89, textLeft, 318, 39, 44);
var bottomCard = PreviewPlacement.ForRow(listWidth, 488, 89, textLeft, 318, 39, 444);
Check(topCard is { Top: 4, PointerTop: 34 } && bottomCard is { PointerTop: 434 } &&
        bottomCard.Value.Top + bottomCard.Value.Height == 484,
    "Top and bottom previews stay within the file list and point back to their thumbnails.");
var middleCard = PreviewPlacement.ForRow(listWidth, 540, 89, textLeft, 318, 39, 270);
Check(middleCard is { Left: 102, Width: 330, PointerTop: 260 } &&
        middleCard.Value.Top + middleCard.Value.Height / 2 == 270,
    "A middle preview is centered vertically, to the right of the hovered thumbnail.");
var compactCard = PreviewPlacement.ForRow(326, 132, 89, textLeft, 146, 39, 4);
Check(compactCard is { Top: 0, Height: <= 132 } && compactCard.Value.Left + compactCard.Value.Width <= 326 - 60 &&
        compactCard.Value.PointerTop > compactCard.Value.Top,
    "A compact preview leaves the scrollbar and remove buttons exposed, even for a partially visible row.");
Check(PreviewPlacement.ForRow(216, 400, 89, textLeft, 36, 39, 44) == null &&
        PreviewPlacement.ForRow(listWidth, 85, 89, textLeft, 318, 39, 44) == null &&
        PreviewPlacement.ForRow(listWidth, 488, 89, textLeft, 318, 39, -50) == null,
    "A hidden thumbnail or a viewport too small to fit a preview does not display a card.");
Check(PreviewPlacement.ForRow(540, 600, 89, 108, 366, 39, 330) is { Left: < 108, Width: > 366 } wider &&
        wider.Left + wider.Width > 474 && wider.Left + wider.Width < 486,
    "The preview covers the text column while it fits within the width limit.");
var wideMiddle = PreviewPlacement.ForRow(966, 820, 89, textLeft, 786, 39, 400);
Check(wideMiddle is { Left: 102, Top: 157, Width: 400, Height: 486, PointerTop: 390 },
    "A wide window caps the preview at 400 by 486 and keeps it beside the hovered thumbnail.");
var wideFirst = PreviewPlacement.ForRow(966, 820, 89, textLeft, 786, 39, 44);
var wideLast = PreviewPlacement.ForRow(966, 820, 89, textLeft, 786, 39, 776);
Check(wideFirst is { Height: <= 486 } && wideFirst.Value.Top + wideFirst.Value.Height <= 489 - 19.5 &&
        wideLast is { Height: <= 486 } && wideLast.Value.Top >= 331 + 19.5,
    "Avoiding a neighboring label at either end cannot enlarge the preview past its cap.");
Check(PreviewPlacement.ForRow(966, 189, 89, textLeft, 786, 39, 44) is { Width: 400, Top: >= 0 } shortCard &&
        shortCard.Top + shortCard.Height <= 189,
    "A wide but short window still confines the preview to the list.");
Check(topCard.Value.Top + topCard.Value.Height >= 400 + 19.5 && bottomCard.Value.Top <= 88 - 19.5,
    "Cards extend over the entire adjacent name and size when an edge would split their text.");

var selection = new FileSelection<string>();
var modified = DateTimeOffset.UnixEpoch;
var first = new SelectedFile<string>("first", "Notes.txt", 1024, modified);
var older = new SelectedFile<string>("older", "Photo.jpg", 500, modified.AddDays(-1));
var sameTime = new SelectedFile<string>("tie", "Empty.dat", 0, modified);
var conflict = new SelectedFile<string>("different path", "NOTES.TXT", 123, modified);
Check(selection.Count == 0 && selection.TotalBytes == 0 && selection.Snapshot().Count == 0,
    "A standalone launch starts with an empty selection.");
Check(selection.TryAdd(first) && selection.TryAdd(older) && selection.TryAdd(sameTime),
    "Later additions join the existing selection, including empty files.");
Check(selection.ContainsName(conflict.Name) && !selection.TryAdd(conflict) &&
        selection.Count == 3 && selection.TotalBytes == 1524,
    "A case-insensitive name conflict cannot replace an existing file or inflate the total.");
var preview = selection.Snapshot();
Check(preview.SequenceEqual(new[] { older, first, sameTime }) && preview[0].Size == 500 && preview[1].DisplaySize == "1 KB",
    "Preview and upload keep sizes with their files, oldest first and stable for equal timestamps.");
var rows = selection.Files;
Check(rows.SequenceEqual(preview), "The live file list shows the exact upload order.");
selection.Remove(conflict);
Check(!selection.TryAdd(conflict), "Removing an unselected file cannot release an existing filename.");
var rowChanges = new List<NotifyCollectionChangedEventArgs>();
((INotifyCollectionChanged)rows).CollectionChanged += (_, change) => rowChanges.Add(change);
selection.Remove(first);
Check(ReferenceEquals(selection.Files, rows) && rowChanges.Count == 1 &&
        rowChanges[0].Action == NotifyCollectionChangedAction.Remove &&
        rowChanges[0].OldStartingIndex == 1 && rows.SequenceEqual(new[] { older, sameTime }),
    "Removal updates only the affected row without resetting the scrolled list.");
Check(selection.TotalBytes == 500 && !selection.ContainsName(conflict.Name) && selection.TryAdd(conflict),
    "Removing a file updates the total and frees its name for a replacement.");
var upload = selection.Snapshot();
foreach (var file in upload)
{
    selection.Remove(file);
}
Check(selection.Count == 0 && selection.TotalBytes == 0 && selection.TryAdd(older),
    "Removing the last file resets the total and allows files to be added again.");
Check(upload.Select(f => f.File).SequenceEqual(new[] { "older", "tie", "different path" }),
    "Only the final reviewed files are in the upload snapshot, independent of later edits.");
selection.Clear();
Check(rows.Count == 0 && selection.TotalBytes == 0 && selection.TryAdd(older),
    "Resetting the selection clears the visible rows, total and reserved filenames.");

var mixed = new FileSelection<int>();
var unsorted = Enumerable.Range(0, 512)
    .Select(i => new SelectedFile<int>(i, $"{i}.txt", (ulong)i, modified.AddSeconds((i * 31) % 17)))
    .ToArray();
foreach (var file in unsorted)
{
    mixed.TryAdd(file);
}
Check(mixed.Files.SequenceEqual(unsorted.OrderBy(file => file.DateModified)),
    "Inserting out of order preserves selection order within every timestamp.");
var large = new SelectedFile<int>(-1, "large.bin", ulong.MaxValue, modified);
mixed.TryAdd(large);
mixed.Remove(large);
mixed.Remove(large);
Check(mixed.TotalBytes == unsorted.Sum(file => (double)file.Size),
    "Removing a large file or an already removed file preserves the exact remaining total.");

int attempts = 0;
var error = await UploadRetry.RunAsync(attempt =>
{
    attempts++;
    if (attempt != 0) throw new Exception("Successful upload was retried.");
    return Task.CompletedTask;
});
Check(error == null && attempts == 1, "A successful file is uploaded only once.");

attempts = 0;
error = await UploadRetry.RunAsync(async attempt =>
{
    attempts++;
    await Task.Yield();
    if (attempt == 0) throw new IOException("Connection interrupted.");
});
Check(error == null && attempts == 2, "A transient failure gets exactly one retry.");

attempts = 0;
var finalError = new IOException("Still unavailable.");
error = await UploadRetry.RunAsync(async attempt =>
{
    attempts++;
    await Task.Yield();
    throw attempt == 0 ? new IOException("First failure.") : finalError;
});
Check(ReferenceEquals(error, finalError) && attempts == 2,
    "A permanent failure returns the final error after two attempts.");

attempts = 0;
error = await UploadRetry.RunAsync(attempt =>
{
    attempts++;
    throw new IOException("Cannot open file.");
});
Check(error is IOException && attempts == 2,
    "Synchronous file-open failures also obey the retry limit.");

int policyChecks = 0;
int failedAttempts = 0;
var permanent = await UploadRetry.RunAsync(_ => throw finalError, () => failedAttempts++, _ =>
{
    policyChecks++;
    return false;
});
Check(permanent == finalError && failedAttempts == 1 && policyChecks == 1,
    "A non-retryable failure resets progress once and returns the original error.");

var recovered = await UploadRetry.RunAsync(attempt => Task.CompletedTask);
Check(recovered == null, "A failed file does not prevent a subsequent upload.");

var progressEvents = new List<int>();
error = await UploadRetry.RunAsync(async attempt =>
{
    progressEvents.Add(50);
    await Task.Yield();
    progressEvents.Add(100);
}, onAttemptFailed: () => progressEvents.Add(0));
Check(error == null && progressEvents.SequenceEqual(new[] { 50, 100 }),
    "A successful upload preserves its reported progress without resetting it.");

progressEvents.Clear();
bool attemptCleanedUp = false;
error = await UploadRetry.RunAsync(async attempt =>
{
    if (attempt == 1)
        Check(progressEvents.SequenceEqual(new[] { 50, 0 }),
            "A retry starts after the failed attempt's progress is reset.");
    attemptCleanedUp = false;
    try
    {
        progressEvents.Add(50);
        await Task.Yield();
        if (attempt == 0) throw new IOException("Connection interrupted.");
        progressEvents.Add(100);
    }
    finally
    {
        attemptCleanedUp = true;
    }
}, onAttemptFailed: () =>
{
    Check(attemptCleanedUp, "Attempt cleanup finishes before progress is reset.");
    progressEvents.Add(0);
});
Check(error == null && progressEvents.SequenceEqual(new[] { 50, 0, 50, 100 }),
    "A failed attempt resets progress once; a successful retry preserves it.");

progressEvents.Clear();
error = await UploadRetry.RunAsync(async attempt =>
{
    progressEvents.Add(50);
    await Task.Yield();
    throw finalError;
}, onAttemptFailed: () => progressEvents.Add(0));
Check(ReferenceEquals(error, finalError) && progressEvents.SequenceEqual(new[] { 50, 0, 50, 0 }),
    "Exhausting both attempts clears unconfirmed progress and returns the final error.");

int resetCount = 0;
error = await UploadRetry.RunAsync(attempt => throw new IOException("Cannot open file."),
    onAttemptFailed: () => resetCount++);
Check(error is IOException && resetCount == 2,
    "File-open failures reset progress for each failed attempt.");

// Exercise the same progress calculation used by the transfer view.
progressEvents.Clear();
var batch = new TransferProgress(2, 1000, progressEvents.Add);
batch.ResetAttempt();
batch.Report(250, 150, 300);
batch.Report(250, 151, 300);
batch.Report(250, 100, 300);
batch.Report(250, 300, 300);
batch.Confirm(250);
Check(progressEvents.SequenceEqual(new[] { 0, 12, 25 }),
    "Multipart progress is weighted by file size and ignores repeated or out-of-order updates.");
error = await UploadRetry.RunAsync(attempt =>
{
    if (attempt == 0)
    {
        batch.Report(750, 500, null);
        throw new IOException("Connection dropped.");
    }
    batch.Report(750, 800, 0);
    return Task.CompletedTask;
}, batch.ResetAttempt);
Check(error == null && progressEvents.SequenceEqual(new[] { 0, 12, 25, 75, 25, 99 }),
    "A retry preserves confirmed bytes and waits for the final receipt even without a request size.");
batch.Confirm(750);
Check(batch.Uploaded == 2 && progressEvents.Last() == 100,
    "The final receipt completes the transfer.");

progressEvents.Clear();
batch = new TransferProgress(2, 0, progressEvents.Add);
batch.ResetAttempt();
batch.Report(0, 512, 512);
batch.Confirm(0);
batch.Confirm(0);
Check(progressEvents.SequenceEqual(new[] { 0, 50, 100 }),
    "Empty files advance only on receipt, even when multipart headers were sent.");

progressEvents.Clear();
batch = new TransferProgress(2, 400, progressEvents.Add);
batch.ResetAttempt();
error = await UploadRetry.RunAsync(_ =>
{
    batch.Report(300, 300, null);
    throw finalError;
}, batch.ResetAttempt);
batch.Confirm(100);
Check(error == finalError && batch.Uploaded == 1 && progressEvents.SequenceEqual(new[] { 0, 75, 0, 75, 0, 25 }),
    "Exhausted retries do not count toward a later file's progress or success count.");

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
    Console.WriteLine("PASS: " + message);
}

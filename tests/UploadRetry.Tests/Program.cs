using SnapCopy;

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

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
    Console.WriteLine("PASS: " + message);
}

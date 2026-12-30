using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SnapCopy;
using Windows.Foundation;
using Windows.Storage;
using Windows.Web.Http;
using Windows.Web.Http.Filters;

await CheckUploadQueueAsync();
await ReceiveTests.RunAsync();

int attempts = 0;
try
{
    await UploadRetry.RunAsync(_ =>
    {
        attempts++;
        throw new OperationCanceledException();
    });
    throw new Exception("Cancellation should reach the caller.");
}
catch (OperationCanceledException)
{
    Check(attempts == 1, "Canceled uploads bypass automatic retries.");
}

var progressEvents = new List<int>();
var batch = new TransferProgress(2, 1000, progressEvents.Add);
batch.ResetAttempt();
batch.Reject(900);
batch.Confirm(100);
Check(batch.Uploaded == 1 && progressEvents.SequenceEqual(new[] { 0, 100 }),
    "A rejected file leaves the progress total without counting as a success.");

using var environment = new TestFilter();
using var environmentClient = new HttpClient(environment);
environment.Reply = (method, route, auth, body) =>
{
    Check(method == "GET" && route == "/environment" && !auth && body == "", "Fetch public limits without credentials.");
    return (200, """{"maxFileBytes":100000000,"maxFilesPerTransfer":1000,"maxTransferBytes":1073741824,"uploadRetentionMinutes":60}""");
};
var settings = await TransferApi.GetEnvironmentAsync(environmentClient);
Check(settings is { MaxFilesPerTransfer: 1000, UploadRetentionMinutes: 60 }, "Load public limits and retention.");
environment.Reply = (_, _, _, _) =>
    (200, """{"maxFileBytes":1,"maxFilesPerTransfer":0,"maxTransferBytes":2,"uploadRetentionMinutes":60}""");
Check(await TransferApi.GetEnvironmentAsync(environmentClient) == null, "Ignore invalid environment values.");
foreach (var (status, code, message) in new[]
{
    (400, "FILENAME_TOO_LONG", "too long"), (413, "FILE_TOO_LARGE", "100 MB"),
    (413, "FILE_COUNT_EXCEEDED", "files"), (413, "TRANSFER_TOO_LARGE", "1 GiB"),
    (413, "STORAGE_FULL", "storage"), (503, "UPLOAD_LIMIT_REACHED", "uploads"),
    (503, "TRANSFER_LIMIT_REACHED", "transfers"), (400, "STORAGE_FULL", "Check the file")
})
{
    Check(UploadError.Describe(status, code, settings).Contains(message), $"Use {code} only with its matching HTTP status {status}.");
}
Check(TransferSettings.Rejection("a", 100000000, true, settings) == null &&
        TransferSettings.Rejection("a", 100000001, false, settings).Contains("100 MB"),
    "Both modes respect the public file limit before encryption.");
Check(TransferSettings.Rejection("a", 0, true, new TransferSettings(1, 1, 40, 1)) != null &&
        TransferSettings.Rejection("a", 0, false, new TransferSettings(1, 1, 40, 1)) == null &&
        TransferSettings.Rejection("a", ulong.MaxValue, true, null) == null,
    "Allow for secure framing and tolerate an unavailable environment.");
Check(TransferSettings.Rejection(new string('é', 75) + "a", 1, true, null) == null &&
        TransferSettings.Rejection(new string('é', 76), 1, true, null) != null &&
        TransferSettings.Rejection(new string('a', 191), 1, false, null) == null &&
        TransferSettings.Rejection(new string('a', 192), 1, false, null) != null,
    "Filename limits count UTF-8 bytes in each mode.");
foreach (var (key, valid) in new[] { (" 123 ", false), ("abe\u0301", false), ("a🔑b", false),
    ("a🔑bc", true), (new string('北', 342), false), (new string('a', 1024), true) })
{
    Check(SecureTransfer.KeysMatch(key, key) == valid, "Check normalized key length in Unicode code points and UTF-8 bytes.");
}
Check(SecureTransfer.KeysMatch("cafe\u0301", "café") && !SecureTransfer.KeysMatch("café", "café ") &&
        !SecureTransfer.KeysMatch("abcd", "abcd\ud800") && !SecureTransfer.KeysMatch("abcd\ud800", "abcd"),
    "Match canonically equivalent keys, preserve spaces and tolerate incomplete input in either field.");
var wordFile = await StorageFile.GetFileFromPathAsync(Path.Combine(AppContext.BaseDirectory, "English.txt"));
var words = (await FileIO.ReadLinesAsync(wordFile)).ToArray();
var phrase = SecureTransfer.GeneratePassphrase(words).Split(' ');
Check(words.Distinct().Count() == 2048 && phrase.Length == 6 && phrase.All(words.Contains),
    "Generate six words from the shared English list.");

var secret = Encoding.UTF8.GetBytes("fixture words for cafe\u0301".Normalize());
var id = Guid.NewGuid();
using var secure = new SecureTransfer(id, secret);
using var manifest = JsonDocument.Parse(secure.Manifest);
var json = manifest.RootElement;
Check(secret.All(b => b == 0) && json.EnumerateObject().Count() == 5 &&
        json.GetProperty("version").GetInt32() == 2 && json.GetProperty("salt").GetString().Length == 22 &&
        json.GetProperty("nonce").GetString().Length == 32 && json.GetProperty("wrappedTransferKey").GetString().Length == 64 &&
        json.GetProperty("kdf").GetProperty("algorithm").GetString() == "Argon2id",
    "Create a v2 manifest and clear the secret.");
var filename = secure.EncryptName("résumé 北.txt");
Check(filename != secure.EncryptName("résumé 北.txt") && !filename.Contains("résumé") &&
        secure.EncryptName(new string('a', 151)).Length == 255, "Randomize encrypted filename tokens.");
foreach (int size in new[] { 0, 1, 1048575, 1048576, 1048577, 2097152 })
{
    using var input = new MemoryStream(new byte[size]);
    using var output = new MemoryStream();
    await secure.EncryptAsync(input, output, filename, false, CancellationToken.None);
    output.Position = 0;
    using var decoded = new MemoryStream();
    await secure.DecryptAsync(output, decoded, filename, output.Length, false, default);
    Check(decoded.Length == size, $"Verify and decrypt all {size} bytes.");
    Check((ulong)output.Length == SecureTransfer.EncryptedSize((ulong)size), $"Frame {size} bytes including a final record.");
}

var root = Directory.CreateTempSubdirectory("SnapCopy-Transfer-");
try
{
    var path = Path.Combine(root.FullName, "résumé 北.txt");
    await File.WriteAllTextAsync(path, "local fixture");
    var file = await StorageFile.GetFileFromPathAsync(path);
    var folder = await StorageFolder.GetFolderFromPathAsync(root.FullName);

    foreach (bool encrypted in new[] { false, true })
    {
        using var filter = new TestFilter();
        using var client = new HttpClient(filter);
        var api = new TransferApi(id, encrypted, client);
        var prefix = encrypted ? "/secure" : "";
        Check(api.Link == $"https://snapcopy.cc{prefix}/download/{id:D}", "Share only the public web URL.");
        filter.Reply = (method, route, auth, body) =>
        {
            Check(method == "PUT" && route == $"{prefix}/transfer/{id:D}" && !auth && body.Length == 0,
                "Create with an empty body and no token.");
            return (201, JsonSerializer.Serialize(new { writeToken = TestFilter.Token, expiresAt = TestFilter.Deadline }));
        };
        int publications = 0;
        if (encrypted)
        {
            var create = filter.Reply;
            filter.Reply = (method, route, auth, body) =>
            {
                if (!auth) return create(method, route, auth, body);
                Check(method == "PUT" && route == $"/secure/manifest/{id:D}" && body == secure.Manifest,
                    "Publish only the authenticated manifest.");
                return ++publications == 1 ? (503, "") : (204, "");
            };
        }
        var setup = await UploadRetry.RunAsync(_ => api.InitializeAsync(encrypted ? secure : null, CancellationToken.None),
            shouldRetry: UploadError.CanRetry);
        Check(setup == null && api.Ready && api.Deadline > api.Now && publications == (encrypted ? 2 : 0), "Accept a current grant and retry only the manifest.");
        SecureUpload staged = null;
        if (encrypted)
        {
            await RejectsAsync<InvalidOperationException>(() => api.UploadAsync(file, null, default, null), "Never fall back to plaintext for Secure Copy.");
            staged = new SecureUpload();
            await staged.PrepareAsync(secure, file, filename, folder, default);
        }
        var storedName = encrypted ? filename : file.Name;
        var fileId = Guid.NewGuid();
        filter.Reply = (method, route, auth, body) =>
        {
            Check(method == "POST" && route == $"{prefix}/upload/{id:D}" && auth &&
                    body.Contains("file") && (!encrypted || (body.Contains(filename) && !body.Contains(file.Name) && !body.Contains("local fixture"))),
                "Authenticate multipart uploads without disclosing secure names.");
            return (200, JsonSerializer.Serialize(new { uuid = fileId, filename = storedName }));
        };
        var receipt = await api.UploadAsync(file, staged, CancellationToken.None, new Progress<HttpProgress>());
        Check(receipt == fileId && api.HasUploads, "Read the file UUID independently of the name and transfer UUID.");
        await RejectsAsync<InvalidOperationException>(() => api.UploadAsync(file, staged, default, null), "Reject duplicate file UUIDs across receipts.");
        filter.Reply = (_, _, _, _) => (200, JsonSerializer.Serialize(new { filename = storedName }));
        await RejectsAsync<InvalidOperationException>(() => api.UploadAsync(file, staged, default, null), "Reject a receipt with no UUID.");
        foreach (var uuid in TestFilter.InvalidIds)
        {
            filter.Reply = (_, _, _, _) => (200, JsonSerializer.Serialize(new { uuid, filename = storedName }));
            await RejectsAsync<InvalidOperationException>(() => api.UploadAsync(file, staged, default, null), "Reject a noncanonical file UUID.");
        }

        var replacement = Guid.NewGuid();
        var sent = await File.ReadAllBytesAsync((staged?.File ?? file).Path);
        int posts = 0;
        filter.Reply = (method, route, auth, body) =>
        {
            Check(method == "POST" && route == $"{prefix}/upload/{id:D}" && auth &&
                filter.RequestBytes.AsSpan().IndexOf(sent) >= 0 && (!encrypted || body.Contains(filename)),
                "Retry under the original multipart name with the exact prepared bytes.");
            if (++posts == 1) return (504, "");
            return (200, JsonSerializer.Serialize(new { uuid = replacement, filename = storedName }));
        };
        var retry = await UploadRetry.RunAsync(_ => api.UploadAsync(file, staged, default, null),
            shouldRetry: UploadError.CanRetry);
        Check(retry == null && posts == 2, "Retry once after a lost upload response.");
        if (encrypted)
        {
            filter.Reply = (_, _, _, _) => (200, JsonSerializer.Serialize(new { uuid = Guid.NewGuid(), filename = "other" }));
            await RejectsAsync<InvalidOperationException>(() => api.UploadAsync(file, staged, default, null), "Reject a mismatched encrypted receipt.");
            await staged.ClearAsync();
            Check(Directory.GetFiles(root.FullName).Length == 1, "Remove staged ciphertext after upload.");

            var image = await StorageFile.GetFileFromPathAsync(Path.Combine(AppContext.BaseDirectory, "Splash.png"));
            var picture = new SecureUpload();
            await picture.PrepareAsync(secure, image, secure.EncryptName(image.Name), folder, default);
            Check(picture.Preview is { Length: > 41 } && !Encoding.ASCII.GetString(picture.Preview, 0, 4).Equals("RIFF"),
                "Encode and encrypt a local WebP preview.");
            filter.Reply = (method, route, auth, body) =>
            {
                Check(method == "POST" && route == $"/secure/upload/{id:D}" && auth &&
                        body.Contains("thumbnail") && body.Contains(picture.Name) && !body.Contains(image.Name),
                    "Send the encrypted preview with its matching file.");
                return (200, JsonSerializer.Serialize(new { uuid = Guid.NewGuid(), filename = picture.Name }));
            };
            await api.UploadAsync(image, picture, default, null);
            await picture.ClearAsync();
            Check(picture.Preview == null && picture.File == null && Directory.GetFiles(root.FullName).Length == 1,
                "Release the preview and remove its temporary file.");
        }
        api.FinishUploads();
        Check(api.Ready && !api.Authorized, "Release sender credentials before showing the download link.");
        await RejectsAsync<InvalidOperationException>(() => api.UploadAsync(file, staged, default, null), "Block writes after finishing uploads.");
        filter.Reply = (method, route, auth, body) =>
        {
            Check(method == "GET" && route == $"{prefix}/download/{id:D}" && !auth, "List without sender authorization.");
            var entry = new { uuid = replacement, filename = storedName, size = 50, expiresAt = TestFilter.Deadline };
            return (200, JsonSerializer.Serialize(new { files = new[] { entry } }));
        };
        var files = await api.ListAsync(CancellationToken.None);
        Check(files[replacement] > api.Now && !files.ContainsKey(receipt) && api.GetAvailability(files, api.Now).Count == 1,
            "Only the current UUID counts after replacement under the same name.");
        var now = api.Deadline.AddMinutes(-10);
        files[replacement] = now;
        files[Guid.NewGuid()] = now.AddMinutes(1);
        Check(api.GetAvailability(files, now).Count == 0, "An unrelated UUID cannot revive an expired upload.");
        files[replacement] = now.AddMinutes(2);
        files[receipt] = api.Deadline.AddMinutes(1);
        Check(api.GetAvailability(files, now) == (2, files[replacement]),
            "Count only confirmed, unexpired files and ignore unrelated deadlines.");
        Check(api.GetAvailability(files, files[replacement]) == (1, api.Deadline),
            "Drop files at their expiry and cap the next check at the transfer deadline.");
        Check(api.GetAvailability(files, api.Deadline).Count == 0,
            "Hide even later-dated files when the transfer expires.");
        if (encrypted)
        {
            var entry = new { uuid = replacement, filename = secure.EncryptName(file.Name), size = 50, expiresAt = TestFilter.Deadline };
            filter.Reply = (_, _, _, _) => (200, JsonSerializer.Serialize(new { files = new[] { entry } }));
            await RejectsAsync<InvalidOperationException>(() => api.ListAsync(default), "Reject a changed encrypted name for a confirmed file UUID.");
        }
        filter.Reply = (method, route, auth, body) =>
        {
            Check(method == "HEAD" && route == $"{prefix}/transfer/{id:D}" && !auth, "Check transfer access without renewing it.");
            return (204, "");
        };
        await api.CheckAsync(CancellationToken.None);
        filter.DeadlineHeader = null;
        await RejectsAsync<InvalidOperationException>(() => api.CheckAsync(default), "A HEAD response requires a transfer deadline.");
        filter.DeadlineHeader = DateTimeOffset.UtcNow.AddMinutes(-1).ToString("O");
        await RejectsAsync<InvalidOperationException>(() => api.CheckAsync(default), "Reject an expired transfer.");
        filter.DeadlineHeader = TestFilter.Deadline;
        foreach (int status in new[] { 400, 401, 403, 404, 408, 409, 413, 415, 422, 429, 500, 502, 503, 504 })
        {
            int tries = 0;
            filter.Reply = (_, _, _, _) =>
            {
                tries++;
                return (status, status == 413 ? """{"code":"STORAGE_FULL"}""" : "bad gateway");
            };
            var failure = await UploadRetry.RunAsync(_ => api.ListAsync(CancellationToken.None),
                shouldRetry: UploadError.CanRetry);
            Check(failure is UploadError error && error.Status == status && tries == (status == 408 || status >= 500 ? 2 : 1) &&
                    (status != 413 || error.Message.Contains("storage is full")), $"Honor HTTP {status} even without JSON.");
        }
        api.Forget();
        Check(!api.Authorized && !api.Ready && api.Deadline == default, "Closing a transfer clears the sender credentials, deadline and upload state.");
        Check(!api.HasUploads && api.GetAvailability(files, now).Count == 0, "A closed transfer cannot expose a cached link.");
        await RejectsAsync<InvalidOperationException>(() => api.UploadAsync(file, null, default, null), "Reject uploads after closing a transfer.");
        filter.Reply = (method, route, auth, _) =>
        {
            Check(method == "PUT" && route == $"{prefix}/transfer/{id:D}" && !auth,
                "A new grant request never reuses the previous sender token.");
            return (201, JsonSerializer.Serialize(new { writeToken = "invalid", expiresAt = TestFilter.Deadline }));
        };
        await RejectsAsync<InvalidOperationException>(() => api.InitializeAsync(encrypted ? secure : null, default), "Reject a malformed write token.");
    }
}
finally
{
    root.Delete(true);
}

Summary("transfer");

static async Task CheckUploadQueueAsync()
{
    var queue = new UploadQueue();
    var sent = new List<int>();
    var confirmed = new List<int>();
    var progressEvents = new List<int>();
    var batch = new TransferProgress(3, 300, progressEvents.Add);
    var counts = new List<int>();
    batch.FileConfirmed += () => counts.Add(batch.Uploaded);
    batch.ResetAttempt();
    var cleanedUp = false;
    var resets = 0;
    var secondPause = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var upload = queue.RunAsync(3, (index, token) =>
    {
        sent.Add(index);
        if (index == 1 && resets < 2)
        {
            try
            {
                cleanedUp = false;
                batch.Report(100, 50, 100);
                queue.Pause();
                queue.Pause();
                token.ThrowIfCancellationRequested();
            }
            finally
            {
                cleanedUp = true;
            }
        }
        confirmed.Add(index);
        batch.Confirm(100);
        return Task.CompletedTask;
    }, () =>
    {
        resets++;
        batch.ResetAttempt();
        Check(cleanedUp && batch.Uploaded == 1 && progressEvents.Last() == 33,
            "Pause waits for cleanup and keeps confirmed progress.");
        if (resets == 2) secondPause.SetResult();
    }, CancellationToken.None);
    Check(queue.Paused && !upload.IsCompleted && sent.SequenceEqual(new[] { 0, 1 }),
        "Pause holds the queue until Resume is selected.");
    queue.Resume();
    await secondPause.Task.WaitAsync(TimeSpan.FromSeconds(5));
    Check(queue.Paused && !upload.IsCompleted && sent.SequenceEqual(new[] { 0, 1, 1 }),
        "A second pause still holds the same unconfirmed file.");
    queue.Resume();
    await upload.WaitAsync(TimeSpan.FromSeconds(5));
    Check(!queue.Paused && resets == 2 && sent.SequenceEqual(new[] { 0, 1, 1, 1, 2 }) &&
            confirmed.SequenceEqual(new[] { 0, 1, 2 }) && progressEvents.Last() == 100,
        "Resume restarts the interrupted file without resending confirmed files.");
    Check(counts.SequenceEqual(new[] { 1, 2, 3 }) && batch.Summary == "3 of 3 files uploaded.",
        "The confirmation count updates exactly once per receipt, including after a pause.");

    sent.Clear();
    using var stopped = new CancellationTokenSource();
    var paused = queue.RunAsync(2, (index, token) =>
    {
        sent.Add(index);
        queue.Pause();
        token.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }, () => { }, stopped.Token);
    stopped.Cancel();
    try
    {
        await paused.WaitAsync(TimeSpan.FromSeconds(5));
        throw new Exception("Close should stop a paused upload.");
    }
    catch (OperationCanceledException)
    {
        Check(!queue.Paused && sent.SequenceEqual(new[] { 0 }), "Closing while paused releases the wait without retrying.");
    }

    sent.Clear();
    var lateReceipt = queue.RunAsync(2, (index, _) =>
    {
        sent.Add(index);
        if (index == 0) queue.Pause();
        return Task.CompletedTask;
    }, () => { }, CancellationToken.None);
    Check(!lateReceipt.IsCompleted && queue.Paused && sent.SequenceEqual(new[] { 0 }),
        "A receipt during pause does not start the next file.");
    queue.Resume();
    await lateReceipt.WaitAsync(TimeSpan.FromSeconds(5));
    Check(sent.SequenceEqual(new[] { 0, 1 }), "A receipt arriving during pause is counted only once.");

    await queue.RunAsync(1, (_, _) =>
    {
        queue.Pause();
        return Task.CompletedTask;
    }, () => throw new Exception("Unexpected reset after the last receipt."), CancellationToken.None);
    Check(!queue.Paused, "A late pause cannot hold an already completed batch.");

    var attempts = 0;
    await queue.RunAsync(1, async (_, token) =>
    {
        if (++attempts == 1)
        {
            queue.Pause();
            queue.Resume();
            await Task.Yield();
            token.ThrowIfCancellationRequested();
        }
    }, () => { }, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
    Check(attempts == 2 && !queue.Paused, "Selecting Resume during cleanup does not lose the resume request.");

    using var closed = new CancellationTokenSource();
    try
    {
        await queue.RunAsync(1, (_, token) =>
        {
            closed.Cancel();
            token.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }, () => throw new Exception("Unexpected retry after window closure."), closed.Token);
        throw new Exception("Closing the window should stop the upload.");
    }
    catch (OperationCanceledException)
    {
        Check(closed.IsCancellationRequested, "Closing the window cancels the queue without prompting.");
    }
}

// Use the actual Windows HTTP objects but never forward requests to the network.
sealed class TestFilter : IHttpFilter
{
    public static readonly string Token = new('a', 43);
    public static readonly string Deadline = DateTimeOffset.UtcNow.AddMinutes(60).ToString("O");
    public static readonly string[] InvalidIds = { "", "bad", Guid.Empty.ToString(), Guid.NewGuid().ToString("N"),
        "5B1ACC83-EF69-42F0-A82B-E297D053184D", Guid.NewGuid() + " ", "../" + Guid.NewGuid() };
    public string DeadlineHeader { get; set; } = Deadline;
    public DateTimeOffset? ServerDate { get; set; }
    public byte[] RequestBytes { get; private set; }
    public Func<string, string, bool, string, (int, object)> Reply { get; set; }

    public IAsyncOperationWithProgress<HttpResponseMessage, HttpProgress> SendRequestAsync(HttpRequestMessage request)
    {
        return AsyncInfo.Run<HttpResponseMessage, HttpProgress>(async (_, _) =>
        {
            var url = request.RequestUri.AbsoluteUri;
            const string api = "https://snapcopy.cc/api/v2";
            if (!url.StartsWith(api + "/")) throw new Exception("Wrong API URL.");
            RequestBytes = request.Content == null ? [] : (await request.Content.ReadAsBufferAsync()).ToArray();
            var auth = request.Headers.Authorization;
            if (auth != null && auth.ToString() != "Bearer " + Token) throw new Exception("Wrong credentials.");
            var (status, data) = Reply(request.Method.Method, url[api.Length..], auth != null, Encoding.UTF8.GetString(RequestBytes));
            var bytes = data as byte[] ?? Encoding.UTF8.GetBytes((string)data);
            var response = new HttpResponseMessage((HttpStatusCode)status)
            {
                Content = new HttpBufferContent(bytes.AsBuffer())
            };
            response.Content.Headers.ContentLength = (ulong)bytes.Length;
            if (ServerDate.HasValue) response.Headers.Date = ServerDate.Value;
            if (DeadlineHeader != null) response.Headers.Append("Transfer-Expires-At", DeadlineHeader);
            return response;
        });
    }

    public void Dispose() { }
}

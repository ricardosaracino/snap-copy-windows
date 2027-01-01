using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SnapCopy;
using Windows.Data.Json;
using Windows.Storage;
using Windows.Web.Http;

internal static class ReceiveTests
{
    private const string Id = "2a974d7a-4b88-4510-aec1-44a114f29833";
    private const string FileId = "1c440574-62db-41bb-970b-a32e7736acf7";
    private const string ReplacementId = "b1ba3a07-8acb-4055-9b1d-e2982dc7be0e";

    internal static async Task RunAsync()
    {
        Check(TransferProgress.SaveSummary(0, 1, 0, 0) == ("0 of 1 file saved · ", "0 failed", " · 0 burned"),
            "Show zero failures and burns with singular receive text");
        Check(TransferProgress.SaveSummary(1, 4, 0, 1) == ("1 of 4 files saved · ", "0 failed", " · 1 burned"),
            "Include a burned file once in the saved count");
        Check(TransferProgress.SaveSummary(2, 5, 1, 0) == ("2 of 5 files saved · ", "1 failed", " · 0 burned"),
            "Keep the failure count separate so only that count turns red");

        foreach (var secure in new[] { false, true })
        {
            await CheckSessionAsync(secure);
        }

        await CheckDownloadsAsync();
        await CheckQueueAsync();
        await CheckEncryptionAsync();
    }

    private static string Grant(string id = Id, string token = null, int seconds = 600)
    {
        // Deliberate local/server clock skew.
        var serverTime = DateTimeOffset.UtcNow.AddHours(-4);
        return JsonSerializer.Serialize(new
        {
            uuid = id,
            writeToken = token ?? TestFilter.Token,
            serverTime,
            expiresAt = serverTime.AddSeconds(seconds)
        });
    }

    private static async Task CheckSessionAsync(bool secure)
    {
        using var filter = new TestFilter();
        using var client = new HttpClient(filter);
        var mode = secure ? "secure" : "standard";
        var prefix = secure ? "/secure" : "";
        var filename = secure ? new string('a', 56) : "report.txt";
        var status = $"/receive/{Id}?mode={mode}";
        var ticket = new string('t', 43);
        filter.Reply = (method, url, auth, body) =>
        {
            if (method == "POST" && url == "/receive" && !auth && body == JsonSerializer.Serialize(new { mode }))
                return (201, Grant());
            if (method == "GET" && url == status && auth && body == "")
                return (200, JsonSerializer.Serialize(new
                {
                    receiptToken = TestFilter.Reader,
                    readable = false,
                    serverTime = DateTimeOffset.UtcNow,
                    expiresAt = DateTimeOffset.UtcNow.AddMinutes(5)
                }));
            if (method == "POST" && url == "/event-tickets" && auth &&
                body == JsonSerializer.Serialize(new { kind = "receive", id = Id, mode }))
                return (201, JsonSerializer.Serialize(new { ticket, expiresAt = DateTimeOffset.UtcNow.AddSeconds(30) }));
            if (method == "DELETE" && url == status && auth && body == "")
                return (200, "{\"readable\":true}");
            if (method == "GET" && url == $"{prefix}/download/{Id}" && !auth && body == "")
                return (200, Listing(filename));
            throw new Exception($"Unexpected request to {url}");
        };
        var session = await ReceiveSession.CreateAsync(secure, default, client);
        Check(session.Link == $"https://snapcopy.cc{prefix}/send/{Id}#{TestFilter.Token}" &&
            session.Deadline > DateTimeOffset.UtcNow.AddMinutes(9), $"{mode} private QR fragment and server clock");
        Check(!await session.CheckAsync(default) && session.Deadline < DateTimeOffset.UtcNow.AddMinutes(6),
            "Use the shorter status deadline");
        Check((await session.TicketAsync(default)).Value == ticket, "Request a ticket with a scoped bearer token");
        Check(await session.StopAsync(default) && session.Link == null, "Stop drops private link and includes last arrival");
        var last = (await session.Downloads.FilesAsync(default)).Single();
        Check(last.TransferId == Guid.Parse(Id) && last.FileId == Guid.Parse(FileId) && last.Name == filename,
            "List the last file by UUID after stopping without bearer credentials");
        await RejectsAsync<UploadError>(() => session.TicketAsync(default), "Closed grant cannot get another ticket");

        var available = filter.Reply;
        using (var live = new ReceiveController(secure))
        {
            var checkedStatus = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var afterFailedClose = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var closeAttempts = 0;
            filter.Reply = (method, url, auth, body) =>
            {
                if (url == "/event-tickets") return (closeAttempts == 0 ? 404 : 503, "");
                if (method == "DELETE" && ++closeAttempts == 1) return (503, "");
                if (method == "GET" && url == status)
                    (closeAttempts == 0 ? checkedStatus : afterFailedClose).TrySetResult();
                return available(method, url, auth, body);
            };

            await live.StartAsync(client);
            await checkedStatus.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Check(live.Active && live.Link != null, $"{mode}: Fall back to HTTP when the ticket endpoint is unavailable");
            Check(!await live.StopAsync() && live.Active, $"{mode}: Keep the invitation after a failed close");
            await afterFailedClose.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Check(await live.StopAsync() && !live.Active && live.Files.Count == 1,
                $"{mode}: Resume updates after a failed close and reconcile the final arrival");
        }

        using var controller = new ReceiveController(secure);
        controller.Suspend();
        filter.Reply = (_, _, _, _) => (404, "");
        await controller.StartAsync(client);
        Check(controller.Error == "Receiving isn’t available on this server." && !controller.Active,
            "Identify a server without the receive endpoint");
        filter.Reply = available;
        await controller.StartAsync(client);
        Check(await controller.StopAsync() && controller.Files.Count == 1 && !controller.Active,
            "A final file arriving during stop remains reviewable");

        var snapshot = controller.Files;
        var resumed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        controller.Changed += () =>
        {
            if (!controller.Checking) resumed.TrySetResult();
        };
        controller.Resume();
        await resumed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(controller.Error == null && ReferenceEquals(controller.Files, snapshot), "Keep the same reviewed list after reconnecting without changes");
        var respond = filter.Reply;
        filter.Reply = (_, _, _, _) => (503, "");
        await controller.RefreshAsync();
        Check(controller.Error != null && ReferenceEquals(controller.Files, snapshot), "Keep the reviewed files during a connection failure");
        filter.Reply = respond;
        resumed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        controller.Tick(DateTimeOffset.UtcNow);
        Check(!controller.Checking && !resumed.Task.IsCompleted, "Wait before retrying a failed file check");
        controller.Tick(DateTimeOffset.UtcNow.AddSeconds(11));
        await resumed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(controller.Error == null && controller.Files.Count == 1, "Recover automatically without a manual action");

        filter.Reply = (_, _, _, _) => (200, Listing(filename, burn: true));
        await controller.RefreshAsync();
        var protectedFile = controller.FindFile(last.FileId);
        Check(protectedFile is { Burn: true } && protectedFile.SameVersion(last) &&
            !controller.IsCurrent(last) && controller.IsCurrent(protectedFile),
            $"{mode}: Keep the row when burn changes but require the updated policy on download");
        var protectedSnapshot = controller.Files;
        await controller.RefreshAsync();
        Check(ReferenceEquals(protectedSnapshot, controller.Files), $"{mode}: Ignore a repeated burn notification");
        filter.Reply = respond;
        await controller.RefreshAsync();
        Check(controller.IsCurrent(last) && !controller.IsCurrent(protectedFile) &&
            controller.FindFile(last.FileId).SameVersion(protectedFile),
            $"{mode}: Switch burn off on the same file without accepting a stale download");

        var arrivals = new[]
        {
            new { burn = false, uuid = FileId, filename, size = 3, expiresAt = TestFilter.Deadline },
            new { burn = false, uuid = ReplacementId, filename, size = 3, expiresAt = DateTimeOffset.UtcNow.AddMinutes(2).ToString("O") }
        };
        filter.Reply = (_, _, _, _) => (200, JsonSerializer.Serialize(new { files = arrivals }));
        await controller.RefreshAsync();
        var added = controller.Files.Last();
        Check(controller.Files.Count == 2 && controller.IsCurrent(last) && controller.IsCurrent(added),
            "Index a newly appended file without losing the earlier file");
        Array.Reverse(arrivals);
        await controller.RefreshAsync();
        Check(controller.Files[0].Matches(added) && controller.IsCurrent(last) && controller.IsCurrent(added),
            "Keep both files current when the listing changes order");
        filter.ServerDate = DateTimeOffset.UtcNow.AddMinutes(5);
        await controller.Downloads.FilesAsync(default);
        controller.Tick(DateTimeOffset.UtcNow);
        Check(controller.Files.Count == 1 && controller.IsCurrent(last) && !controller.IsCurrent(added),
            "Expire only the earlier file using server time");
        filter.ServerDate = null;

        controller.BeginBatch();
        filter.Reply = (method, url, auth, _) => method == "GET" && !auth && url == $"{prefix}/download/{Id}"
            ? (200, Listing(filename, fileId: ReplacementId)) : throw new Exception("Unexpected replacement request");
        await controller.RefreshAsync();
        Check(controller.IsCurrent(last), "Keep progress on the reviewed UUID during a batch");
        await controller.EndBatchAsync();
        Check(controller.FindFile(last.FileId) == null && !controller.IsCurrent(last) && controller.IsCurrent(controller.Files.Single()) &&
            controller.Files.Single().FileId == Guid.Parse(ReplacementId),
            "Ignore stale callbacks after an identical name, size and expiry arrive with a new UUID");
        var replacement = controller.Files.Single();
        filter.Reply = (_, _, _, _) => (200, Listing(filename, fileId: ReplacementId, size: 4));
        await controller.RefreshAsync();
        Check(!controller.IsCurrent(replacement) && controller.IsCurrent(controller.Files.Single()) &&
            !controller.Files.Single().SameVersion(replacement),
            "Invalidate callbacks when metadata changes on an existing UUID");
        controller.BeginBatch();
        filter.Reply = (method, url, auth, _) => method == "GET" && !auth && url == $"{prefix}/download/{Id}"
            ? (200, "{\"files\":[]}") : throw new Exception("Unexpected request after stopping");
        await controller.RefreshAsync();
        Check(controller.Files.Count == 1, "Freeze the reviewed selection while saving");
        await controller.EndBatchAsync();
        Check(controller.Files.Count == 0, "Reconcile removals after saving");

        controller.Suspend();
        filter.Reply = available;
        await controller.StartAsync(client);
        filter.Reply = (_, _, _, _) => (503, "");
        Check(!await controller.StopAsync() && controller.Active && controller.Error != null,
            "Keep the invitation open when the stop request fails");
        filter.Reply = (method, url, auth, body) => method == "DELETE" && url == status && auth
            ? (410, "") : available(method, url, auth, body);
        Check(await controller.StopAsync() && !controller.Active && controller.Files.Count == 1 && controller.Error == null,
            "Recover the last upload when the server closes the invitation first");
        filter.ServerDate = DateTimeOffset.UtcNow.AddHours(2);
        await controller.Downloads.FilesAsync(default);
        controller.Tick(DateTimeOffset.UtcNow);
        Check(controller.Files.Count == 0 && !controller.IsCurrent(last), "Expire the last file and its lookup together");
        filter.ServerDate = null;

        foreach (var bad in new[]
        {
            Grant(id: Guid.Empty.ToString()), Grant(token: "bad"), Grant(token: TestFilter.Token + "\n"),
            Grant(token: new string('+', 43)), Grant(seconds: -1), Grant(seconds: 601)
        })
        {
            filter.Reply = (_, _, _, _) => (201, bad);
            await RejectsAsync<InvalidOperationException>(() => ReceiveSession.CreateAsync(secure, default, client),
                "Reject invalid credentials or upload window");
        }
    }

    private static string Listing(string name, string expiresAt = null, string fileId = FileId, long size = 3, bool preview = false, bool burn = false)
    {
        return JsonSerializer.Serialize(new
        {
            files = new[] { new { burn, uuid = fileId, filename = name, size, expiresAt = expiresAt ?? TestFilter.Deadline,
                thumbnailUrl = preview ? $"/thumbnail/{Id}/{fileId}" : null } }
        });
    }

    private sealed class FullDisk : MemoryStream
    {
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            Task.FromException(new IOException("Destination is full"));
    }

    private sealed class CancelOnProgress(CancellationTokenSource request) : IProgress<long>
    {
        public void Report(long bytes) => request.Cancel();
    }

    private static async Task CheckQueueAsync()
    {
        foreach (var sequential in new[] { false, true })
        {
            using var queue = new DownloadQueue<int>(sequential);
            var limit = sequential ? 1 : 3;
            var started = new int[6];
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var selected = Enumerable.Repeat(true, started.Length).ToArray();
            Task Save(int index)
            {
                Interlocked.Increment(ref started[index]);
                return release.Task;
            }

            Task Schedule(int index, bool individual = false) =>
                queue.SaveAsync(index, individual, i => selected[i], Save);

            var downloads = Enumerable.Range(0, started.Length).Select(i => Schedule(i)).ToArray();
            Check(started.Take(limit).All(count => count == 1) && started.Sum() == limit,
                $"Start at most {limit} downloads at once");
            selected[4] = selected[5] = false;
            await Schedule(0, true);
            await Schedule(5, true);
            Check(queue.Contains(0) && queue.Contains(5) && started.Sum() == limit,
                "Coalesce overlapping individual and bulk requests");
            release.SetResult();
            await Task.WhenAll(downloads).WaitAsync(TimeSpan.FromSeconds(5));
            Check(queue.Empty && started.SequenceEqual(new[] { 1, 1, 1, 1, 0, 1 }),
                "Skip a deselected queued file and honor an explicit download once");
            await Schedule(0, true);
            Check(started[0] == 2 && queue.Empty, "Allow a new request after the previous save finishes");
            await RejectsAsync<IOException>(() => queue.SaveAsync(0, true, _ => true, _ => throw new IOException()),
                "Propagate a failed save to the caller");
            await Schedule(0).WaitAsync(TimeSpan.FromSeconds(5));
            Check(started[0] == 3 && queue.Empty, "Release a failed request and allow a retry on the same row");
        }

        using var canceled = new DownloadQueue<int>(true);
        var active = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = canceled.SaveAsync(0, true, _ => true, _ => active.Task);
        var waiting = canceled.SaveAsync(1, true, _ => true, _ => throw new Exception("Canceled file started"));
        canceled.Cancel();
        active.SetResult();
        await Task.WhenAll(first, waiting).WaitAsync(TimeSpan.FromSeconds(5));
        Check(canceled.Empty && canceled.Token.IsCancellationRequested, "Release active and waiting rows after cancellation");
    }

    private static async Task CheckDownloadsAsync()
    {
        const string downloads = @"D:\My Downloads";
        Check(DownloadDestination.IsDownloads(@"d:\my downloads\", downloads),
            "Recognize the redirected Windows Downloads folder");
        Check(!DownloadDestination.IsDownloads(downloads + @"\SnapCopy.Explorer_123!App", downloads) &&
            !DownloadDestination.IsDownloads(@"C:\Users\Test\Downloads", downloads) &&
            !DownloadDestination.IsDownloads("", downloads) && !DownloadDestination.IsDownloads(null, null),
            "Reject a Downloads subfolder, stale location and missing folder");
        var unsafeNames = new[] { "..", ".", "C:\\x", "a:b", "a/b", "\\\\host\\x", "NUL.txt", "COM1.cfg",
            "lpt¹", "PRN ", "file.", "file ", "a\0b", "ab\u202ec.txt", "con .png", "" };
        Check(!unsafeNames.Any(ReceivedFile.SafeName) && ReceivedFile.SafeName("family photo 北.jpg"),
            "Reject unsafe Windows paths, device names and misleading text");
        using var filter = new TestFilter();
        using var client = new HttpClient(filter);
        var api = new TransferApi(Guid.Parse(Id), false, client);
        var entry = new { filename = "report.txt", size = 3, expiresAt = TestFilter.Deadline };
        filter.Reply = (_, _, _, _) => (200, JsonSerializer.Serialize(new { files = new[] { entry } }));
        await RejectsAsync<InvalidOperationException>(() => api.FilesAsync(default), "Require an explicit file UUID");
        foreach (var uuid in TestFilter.InvalidIds)
        {
            filter.Reply = (_, _, _, _) => (200, Listing("report.txt", fileId: uuid));
            await RejectsAsync<InvalidOperationException>(() => api.FilesAsync(default), "Reject malformed file UUIDs in listings");
        }
        filter.Reply = (_, _, _, _) => (200, Listing("report.txt").Replace("\"burn\":false", "\"burn\":0"));
        await RejectsAsync<InvalidOperationException>(() => api.FilesAsync(default),
            "Decline ambiguous burn policies in a Reverse Copy session.");
        var duplicates = JsonSerializer.Serialize(new
        {
            files = new[] { "report.txt", "other.txt" }
                .Select(filename => new { burn = false, uuid = FileId, filename, entry.size, entry.expiresAt, thumbnailUrl = "preview" })
        });
        filter.Reply = (_, _, _, _) => (200, duplicates);
        await RejectsAsync<InvalidOperationException>(() => api.FilesAsync(default), "Reject duplicate file UUIDs even for different names");
        foreach (var invalid in new[] { Listing("report.txt", size: -1), Listing("report.txt", "invalid") })
        {
            filter.Reply = (_, _, _, _) => (200, invalid);
            await RejectsAsync<InvalidOperationException>(() => api.FilesAsync(default), "Reject invalid size or expiry for a valid file UUID");
        }
        var expiry = TestFilter.Deadline;
        var current = FileId;
        var bytes = "abc";
        var previewReads = 0;
        var confirms = 0;
        var releases = 0;
        var claimPath = $"/transfer/{Id}/claim/{FileId}";
        filter.OriginalClaim = new string('c', 43);
        filter.Reply = (method, url, auth, body) =>
        {
            if (auth || body != "") throw new Exception("Unexpected credentials or body");
            if (method == "POST" && url == claimPath + "/confirm" && filter.SentClaim == filter.OriginalClaim)
            {
                if (++confirms == 1) return (409, "");
                return (200, "{\"burned\":false}");
            }
            if (method == "DELETE" && url == claimPath && filter.SentClaim == filter.OriginalClaim)
            {
                releases++;
                return (204, "");
            }
            if (method != "GET" || filter.SentClaim != null) throw new Exception("Unexpected claim during read");
            if (url == $"/download/{Id}") return (200, Listing("report.txt", expiry, current, preview: true));
            if (url == $"/download/{Id}/{FileId}") return (200, bytes);
            if (url == $"/thumbnail/{Id}/{FileId}")
                return ++previewReads == 1 ? (200, "preview") : (404, "");
            throw new Exception("Unexpected read");
        };
        var file = (await api.FilesAsync(default)).Single();
        var otherId = Guid.NewGuid();
        var otherTransfer = new TransferApi(otherId, false, client);
        var foreign = new ReceivedFile(otherId, false, file.FileId, file.Name, file.Size, file.Expires, file.HasPreview, file.Burn);
        Check(!foreign.SameVersion(file) && !foreign.Matches(file), "Never inherit a row from another transfer with the same file UUID");
        await RejectsAsync<InvalidOperationException>(() => otherTransfer.DownloadAsync(file, null, Stream.Null, false, default),
            "Refuse cross-transfer downloads");
        using var preview = new MemoryStream();
        await api.DownloadAsync(file, null, preview, true, default);
        Check(Encoding.UTF8.GetString(preview.ToArray()) == "preview", "Fetch previews by transfer and file UUID");
        await RejectsAsync<UploadError>(() => api.DownloadAsync(file, null, Stream.Null, true, default),
            "A missing preview does not block the original");
        Check(previewReads == 2, "Request each preview exactly once");
        await RejectsAsync<InvalidOperationException>(() => api.SaveAsync(file, null, null, default),
            "Never fall back to an app-specific subfolder without a destination");
        var root = Directory.CreateTempSubdirectory("SnapCopy-Receive-");
        try
        {
            var folder = await StorageFolder.GetFolderFromPathAsync(root.FullName);
            var path = Path.Combine(root.FullName, file.Name);
            await File.WriteAllTextAsync(path, "original");
            var (saved, confirmed) = await api.SaveAsync(file, null, folder, default);
            Check(confirmed && confirms == 2 && releases == 0, "Retry the confirmation alone after a conflict");
            filter.OriginalClaim = null;
            await RejectsAsync<InvalidDataException>(() => api.SaveAsync(file, null, folder, default), "Require a claim before saving");
            filter.OriginalClaim = new string('d', 43);
            filter.OriginalBurn = true;
            await RejectsAsync<InvalidDataException>(() => api.SaveAsync(file, null, folder, default), "Reject and release changed burn policies");
            filter.OriginalBurn = false;
            Check(releases == 1 && confirms == 2, "Only release a valid unconfirmed claim");
            Check(saved != file.Name && File.ReadAllText(path) == "original" &&
                File.ReadAllText(Path.Combine(root.FullName, saved)) == "abc", "Save collisions without overwriting originals");
            filter.ServerDate = DateTimeOffset.UtcNow.AddHours(2);
            await RejectsAsync<InvalidDataException>(() => api.SaveAsync(file, null, folder, default),
                "Reject a file that expired during the save even when the listing still contains its UUID");
            filter.ServerDate = null;
            await api.FilesAsync(default);
            var valid = filter.Reply;
            filter.Reply = (method, url, auth, body) => url == $"/download/{Id}"
                ? (200, duplicates) : valid(method, url, auth, body);
            await RejectsAsync<InvalidOperationException>(() => api.SaveAsync(file, null, folder, default),
                "Validate the entire final listing even after finding the reviewed file");
            filter.Reply = valid;
            using var interrupted = new CancellationTokenSource();
            await RejectsAsync<OperationCanceledException>(() => api.SaveAsync(file, null, folder, interrupted.Token, new CancelOnProgress(interrupted)),
                "Cancel an in-progress download after the first write");
            Check(releases == 4 && confirms == 2, "Release expired, invalid and canceled saves without confirming them");
            Check(interrupted.IsCancellationRequested && root.GetFiles().Length == 2,
                "Remove the interrupted download without changing earlier saves");
            using var full = new FullDisk();
            try
            {
                await api.DownloadAsync(file, null, full, false, default);
                throw new Exception("Expected a failed disk write");
            }
            catch (IOException error) when (error.Message == "Destination is full")
            {
                Check(full.Length == 0, "A failed write never completes the download");
            }

            var gone = root.CreateSubdirectory("unavailable");
            var unavailable = await StorageFolder.GetFolderFromPathAsync(gone.FullName);
            gone.Delete();
            try
            {
                await api.SaveAsync(file, null, unavailable, default);
                throw new Exception("Expected the folder to be unavailable");
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Check(!Directory.Exists(gone.FullName), "Do not redirect a download when the chosen folder is gone");
            }

            bytes = "ab";
            await RejectsAsync<InvalidDataException>(() => api.SaveAsync(file, null, folder, default), "Reject incomplete downloads");
            bytes = "def";
            current = ReplacementId;
            await RejectsAsync<InvalidDataException>(() => api.SaveAsync(file, null, folder, default),
                "Reject a replaced UUID even when name, size and expiry match");
            current = FileId;
            expiry = DateTimeOffset.UtcNow.AddMinutes(3).ToString("O");
            await RejectsAsync<InvalidDataException>(() => api.SaveAsync(file, null, folder, default), "Reject changed metadata on the reviewed UUID");
            var reads = 0;
            filter.Reply = (_, url, auth, _) =>
            {
                reads++;
                return url == $"/download/{Id}/{FileId}" && !auth ? (404, "") : (200, Listing("report.txt", fileId: ReplacementId));
            };
            await RejectsAsync<UploadError>(() => api.SaveAsync(file, null, folder, default), "A stale UUID fails on 404");
            Check(reads == 1 && File.ReadAllText(Path.Combine(root.FullName, saved)) == "abc",
                "Do not redirect to the replacement or alter a saved copy");
            await RejectsAsync<OperationCanceledException>(() => api.SaveAsync(file, null, folder, new CancellationToken(true)),
                "Cancel before creating output");
            Check(root.GetFiles().Length == 2 && root.GetFiles("*.part").Length == 0, "Clean up failed temporary downloads");
        }
        finally
        {
            root.Delete(true);
        }
    }

    private static async Task CheckEncryptionAsync()
    {
        byte[] Secret() => Encoding.UTF8.GetBytes("sample key");
        var id = Guid.Parse(Id);
        using var writer = new SecureTransfer(id, Secret());
        var manifest = JsonObject.Parse(writer.Manifest);
        using var reader = new SecureTransfer(id, Secret(), manifest);
        var filename = writer.EncryptName("résumé 北.txt");
        Check(reader.DecryptName(filename) == "résumé 北.txt", "Unlock v2 manifest and verify Unicode filenames locally");
        var wrong = Encoding.UTF8.GetBytes("incorrect");
        await RejectsAsync<InvalidDataException>(() => Task.FromResult(new SecureTransfer(id, wrong, manifest)), "Fail on a wrong key");
        Check(wrong.All(b => b == 0), "Clear the secret after an unsuccessful unlock");
        var invalid = JsonObject.Parse(writer.Manifest.Replace("Argon2id", "unknown"));
        await RejectsAsync<InvalidDataException>(() => Task.FromResult(new SecureTransfer(id, Secret(), invalid)), "Reject non-v2 settings");
        using var plain = new MemoryStream(new byte[] { 1, 2, 3 });
        using var encrypted = new MemoryStream();
        await writer.EncryptAsync(plain, encrypted, filename, true, default);
        var data = encrypted.ToArray();
        plain.Position = 0;
        using var original = new MemoryStream();
        await writer.EncryptAsync(plain, original, filename, false, default);
        using var filter = new TestFilter();
        using var client = new HttpClient(filter);
        var api = new TransferApi(id, true, client);
        var released = 0;
        var confirmed = 0;
        filter.OriginalClaim = new string('e', 43);
        filter.OriginalBurn = true;
        var claimPath = $"/secure/transfer/{Id}/claim/{FileId}";
        filter.Reply = (method, url, auth, body) =>
        {
            if (auth || body != "") throw new Exception("Unexpected secure credentials or body");
            if (method == "DELETE" && url == claimPath && filter.SentClaim == filter.OriginalClaim)
            {
                released++;
                return (204, "");
            }
            if (method == "POST" && url == claimPath + "/confirm" && filter.SentClaim == filter.OriginalClaim)
            {
                confirmed++;
                return (200, "{\"burned\":true}");
            }
            if (method != "GET" || filter.SentClaim != null) throw new Exception("Unexpected secure write");
            if (url == $"/secure/download/{Id}") return (200, Listing(filename, size: original.Length, preview: true, burn: true));
            if (url == $"/secure/download/{Id}/{FileId}") return (200, original.ToArray());
            if (url == $"/secure/thumbnail/{Id}/{FileId}") return (200, data);
            throw new Exception($"Unexpected secure request to {url}");
        };
        var file = (await api.FilesAsync(default)).Single();
        Check(file.DisplayName(reader) == "résumé 北.txt", "Show the decrypted name separately from the file UUID");
        foreach (var preview in new[] { false, true })
        {
            using var output = new MemoryStream();
            await api.DownloadAsync(file, reader, output, preview, default);
            Check(output.ToArray().SequenceEqual(plain.ToArray()),
                $"Authenticate the {(preview ? "preview" : "original")} with the encrypted filename on its UUID route");
            var renamed = new ReceivedFile(id, true, file.FileId, writer.EncryptName("other.txt"), file.Size, file.Expires, true, file.Burn);
            using var rejected = new MemoryStream();
            await RejectsAsync<InvalidDataException>(() => api.DownloadAsync(renamed, reader, rejected, preview, default),
                "Reject a different encrypted name for the same file UUID");
            Check(rejected.Length == 0, "Do not write unauthenticated bytes");
        }
        Check(file.Burn && released == 1 && confirmed == 0, "Only the failed original releases a claim");
        var destination = Directory.CreateTempSubdirectory("SnapCopy-Secure-");
        try
        {
            var folder = await StorageFolder.GetFolderFromPathAsync(destination.FullName);
            var renamedBeforeBurn = false;
            var result = await api.SaveAsync(file, reader, folder, default, onBurning: () =>
            {
                renamedBeforeBurn = File.Exists(Path.Combine(destination.FullName, file.DisplayName(reader))) && confirmed == 0;
            });
            Check(renamedBeforeBurn && result.Confirmed && confirmed == 1 && released == 1,
                "Confirm burn only after the authenticated file reaches its final name");
        }
        finally
        {
            destination.Delete(true);
        }

        async Task<byte[]> Open(byte[] input, bool preview)
        {
            using var output = new MemoryStream();
            using var source = new MemoryStream(input);
            await reader.DecryptAsync(source, output, filename, input.Length, preview, default);
            return output.ToArray();
        }
        Check((await Open(data, true)).SequenceEqual(plain.ToArray()), "Decrypt an authenticated preview");
        await RejectsAsync<InvalidDataException>(() => Open(data, false), "Never use preview bytes as an original");
        await RejectsAsync<InvalidDataException>(() => Open(data[..^1], true), "Reject truncation");
        data[^1] ^= 1;
        await RejectsAsync<InvalidDataException>(() => Open(data, true), "Never publish a damaged record");
    }
}

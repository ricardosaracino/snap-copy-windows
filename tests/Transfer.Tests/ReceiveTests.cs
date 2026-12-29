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
    private const string Slug = "cmVwb3J0LnR4dA";

    internal static async Task RunAsync(Action<bool, string> check)
    {
        foreach (var secure in new[] { false, true })
        {
            await CheckSessionAsync(secure, check);
        }

        await CheckDownloadsAsync(check);
        await CheckQueueAsync(check);
        await CheckEncryptionAsync(check);
        CheckEvents(check);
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

    private static async Task CheckSessionAsync(bool secure, Action<bool, string> check)
    {
        using var filter = new TestFilter();
        using var client = new HttpClient(filter);
        var mode = secure ? "secure" : "standard";
        var prefix = secure ? "/secure" : "";
        var status = $"/receive/{Id}?mode={mode}";
        var ticket = new string('t', 43);
        filter.Reply = (method, url, auth, body) =>
        {
            if (method == "POST" && url == "/receive" && !auth && body == JsonSerializer.Serialize(new { mode }))
                return (201, Grant());
            if (method == "GET" && url == status && auth && body == "")
                return (200, JsonSerializer.Serialize(new
                {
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
                return (200, Listing(secure ? Slug : "report.txt"));
            throw new Exception($"Unexpected request to {url}");
        };
        var session = await ReceiveSession.CreateAsync(secure, default, client);
        check(session.Link == $"https://snapcopy.cc{prefix}/send/{Id}#{TestFilter.Token}" &&
            session.Deadline > DateTimeOffset.UtcNow.AddMinutes(9), $"{mode} private QR fragment and server clock");
        check(!await session.CheckAsync(default) && session.Deadline < DateTimeOffset.UtcNow.AddMinutes(6),
            "Use the shorter status deadline");
        check((await session.TicketAsync(default)).Value == ticket, "Request a ticket with a scoped bearer token");
        check(await session.StopAsync(default) && session.Link == null, "Stop drops private link and includes last arrival");
        check((await session.Downloads.FilesAsync(default)).Count == 1, "List after stopping without bearer credentials");
        await RejectAsync(() => session.TicketAsync(default), "Closed grant cannot get another ticket", check);

        using var controller = new ReceiveController(secure);
        controller.Suspend();
        var available = filter.Reply;
        filter.Reply = (_, _, _, _) => (404, "");
        await controller.StartAsync(client);
        check(controller.Error == "Receiving isn’t available on this server." && !controller.Active,
            "Identify a server without the receive endpoint");
        filter.Reply = available;
        await controller.StartAsync(client);
        check(await controller.StopAsync() && controller.Files.Count == 1 && !controller.Active,
            "A final file arriving during stop remains reviewable");

        var snapshot = controller.Files;
        var resumed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        controller.Changed += () =>
        {
            if (!controller.Checking) resumed.TrySetResult();
        };
        controller.Resume();
        await resumed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        check(controller.Error == null && ReferenceEquals(controller.Files, snapshot), "Keep the same reviewed list after reconnecting without changes");
        var respond = filter.Reply;
        filter.Reply = (_, _, _, _) => (503, "");
        await controller.RefreshAsync();
        check(controller.Error != null && ReferenceEquals(controller.Files, snapshot), "Keep the reviewed files during a connection failure");
        filter.Reply = respond;
        resumed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        controller.Tick(DateTimeOffset.UtcNow);
        check(!controller.Checking && !resumed.Task.IsCompleted, "Wait before retrying a failed file check");
        controller.Tick(DateTimeOffset.UtcNow.AddSeconds(11));
        await resumed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        check(controller.Error == null && controller.Files.Count == 1, "Recover automatically without a manual action");
        controller.BeginBatch();
        filter.Reply = (method, url, auth, _) => method == "GET" && !auth && url == $"{prefix}/download/{Id}"
            ? (200, "{\"files\":[]}") : throw new Exception("Unexpected request after stopping");
        await controller.RefreshAsync();
        check(controller.Files.Count == 1, "Freeze the reviewed selection while saving");
        await controller.EndBatchAsync();
        check(controller.Files.Count == 0, "Reconcile removals after saving");

        controller.Suspend();
        filter.Reply = available;
        await controller.StartAsync(client);
        filter.Reply = (_, _, _, _) => (503, "");
        check(!await controller.StopAsync() && controller.Active && controller.Error != null,
            "Keep the invitation open when the stop request fails");
        filter.Reply = (method, url, auth, body) => method == "DELETE" && url == status && auth
            ? (410, "") : available(method, url, auth, body);
        check(await controller.StopAsync() && !controller.Active && controller.Files.Count == 1 && controller.Error == null,
            "Recover the last upload when the server closes the invitation first");

        foreach (var bad in new[]
        {
            Grant(id: Guid.Empty.ToString()), Grant(token: "bad"), Grant(token: TestFilter.Token + "\n"),
            Grant(token: new string('+', 43)), Grant(seconds: -1), Grant(seconds: 601)
        })
        {
            filter.Reply = (_, _, _, _) => (201, bad);
            await RejectAsync(() => ReceiveSession.CreateAsync(secure, default, client),
                "Reject invalid credentials or upload window", check);
        }
    }

    private static string Listing(string name, string expiresAt = null)
    {
        return JsonSerializer.Serialize(new
        {
            files = new[] { new { slug = Slug, filename = name, size = 3, expiresAt = expiresAt ?? TestFilter.Deadline } }
        });
    }

    private sealed class FullDisk : MemoryStream
    {
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            Task.FromException(new IOException("Destination is full"));
    }

    private static async Task CheckQueueAsync(Action<bool, string> check)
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
            check(started.Take(limit).All(count => count == 1) && started.Sum() == limit,
                $"Start at most {limit} downloads at once");
            selected[4] = selected[5] = false;
            await Schedule(0, true);
            await Schedule(5, true);
            check(queue.Contains(0) && queue.Contains(5) && started.Sum() == limit,
                "Coalesce overlapping individual and bulk requests");
            release.SetResult();
            await Task.WhenAll(downloads).WaitAsync(TimeSpan.FromSeconds(5));
            check(queue.Empty && started.SequenceEqual(new[] { 1, 1, 1, 1, 0, 1 }),
                "Skip a deselected queued file and honor an explicit download once");
            await Schedule(0, true);
            check(started[0] == 2 && queue.Empty, "Allow a new request after the previous save finishes");
        }

        using var canceled = new DownloadQueue<int>(true);
        var active = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = canceled.SaveAsync(0, true, _ => true, _ => active.Task);
        var waiting = canceled.SaveAsync(1, true, _ => true, _ => throw new Exception("Canceled file started"));
        canceled.Cancel();
        active.SetResult();
        await Task.WhenAll(first, waiting).WaitAsync(TimeSpan.FromSeconds(5));
        check(canceled.Empty && canceled.Token.IsCancellationRequested, "Release active and waiting rows after cancellation");
    }

    private static async Task CheckDownloadsAsync(Action<bool, string> check)
    {
        const string downloads = @"D:\My Downloads";
        check(DownloadDestination.IsDownloads(@"d:\my downloads\", downloads),
            "Recognize the redirected Windows Downloads folder");
        check(!DownloadDestination.IsDownloads(downloads + @"\SnapCopy.Explorer_123!App", downloads) &&
            !DownloadDestination.IsDownloads(@"C:\Users\Test\Downloads", downloads) &&
            !DownloadDestination.IsDownloads("", downloads) && !DownloadDestination.IsDownloads(null, null),
            "Reject a Downloads subfolder, stale location and missing folder");
        var unsafeNames = new[] { "..", ".", "C:\\x", "a:b", "a/b", "\\\\host\\x", "NUL.txt", "COM1.cfg",
            "lpt¹", "PRN ", "file.", "file ", "a\0b", "ab\u202ec.txt", "con .png", "" };
        check(!unsafeNames.Any(ReceivedFile.SafeName) && ReceivedFile.SafeName("family photo 北.jpg"),
            "Reject unsafe Windows paths, device names and misleading text");
        using var filter = new TestFilter();
        using var client = new HttpClient(filter);
        var api = new TransferApi(Guid.Parse(Id), false, client);
        var expiry = TestFilter.Deadline;
        var bytes = "abc";
        filter.Reply = (method, url, auth, body) =>
        {
            if (auth || method != "GET" || body != "") throw new Exception("Unexpected write during read");
            if (url == $"/download/{Id}") return (200, Listing("report.txt", expiry));
            if (url == $"/download/{Id}/{Slug}") return (200, bytes);
            throw new Exception("Unexpected read");
        };
        var file = (await api.FilesAsync(default)).Single();
        await RejectAsync(() => api.SaveAsync(file, null, null, default),
            "Never fall back to an app-specific subfolder without a destination", check);
        var root = Directory.CreateTempSubdirectory("SnapCopy-Receive-");
        try
        {
            var folder = await StorageFolder.GetFolderFromPathAsync(root.FullName);
            var path = Path.Combine(root.FullName, file.Name);
            await File.WriteAllTextAsync(path, "original");
            var saved = await api.SaveAsync(file, null, folder, default);
            check(saved != file.Name && File.ReadAllText(path) == "original" &&
                File.ReadAllText(Path.Combine(root.FullName, saved)) == "abc", "Save collisions without overwriting originals");
            using var full = new FullDisk();
            try
            {
                await api.DownloadAsync(file, null, full, false, default);
                throw new Exception("Expected a failed disk write");
            }
            catch (IOException error) when (error.Message == "Destination is full")
            {
                check(full.Length == 0, "A failed write never completes the download");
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
                check(!Directory.Exists(gone.FullName), "Do not redirect a download when the chosen folder is gone");
            }

            bytes = "ab";
            await RejectAsync(() => api.SaveAsync(file, null, folder, default), "Reject incomplete downloads", check);
            bytes = "def";
            expiry = DateTimeOffset.UtcNow.AddMinutes(3).ToString("O");
            await RejectAsync(() => api.SaveAsync(file, null, folder, default), "Reject a same-size replacement", check);
            await RejectAsync(() => api.SaveAsync(file, null, folder, new CancellationToken(true)),
                "Cancel before creating output", check);
            check(root.GetFiles().Length == 2 && root.GetFiles("*.part").Length == 0, "Clean up failed temporary downloads");
        }
        finally
        {
            root.Delete(true);
        }
    }

    private static async Task CheckEncryptionAsync(Action<bool, string> check)
    {
        byte[] Secret() => Encoding.UTF8.GetBytes("sample key");
        var id = Guid.Parse(Id);
        using var writer = new SecureTransfer(id, Secret());
        var manifest = JsonObject.Parse(writer.Manifest);
        using var reader = new SecureTransfer(id, Secret(), manifest);
        var slug = writer.EncryptName("résumé 北.txt");
        check(reader.DecryptName(slug) == "résumé 北.txt", "Unlock v2 manifest and verify Unicode filenames locally");
        var wrong = Encoding.UTF8.GetBytes("incorrect");
        await RejectAsync(() => Task.FromResult(new SecureTransfer(id, wrong, manifest)), "Fail on a wrong key", check);
        check(wrong.All(b => b == 0), "Clear the secret after an unsuccessful unlock");
        var invalid = JsonObject.Parse(writer.Manifest.Replace("Argon2id", "unknown"));
        await RejectAsync(() => Task.FromResult(new SecureTransfer(id, Secret(), invalid)), "Reject non-v2 settings", check);
        using var plain = new MemoryStream(new byte[] { 1, 2, 3 });
        using var encrypted = new MemoryStream();
        await writer.EncryptAsync(plain, encrypted, slug, true, default);
        var data = encrypted.ToArray();
        async Task<byte[]> Open(byte[] input, bool preview)
        {
            using var output = new MemoryStream();
            using var source = new MemoryStream(input);
            await reader.DecryptAsync(source, output, slug, input.Length, preview, default);
            return output.ToArray();
        }
        check((await Open(data, true)).SequenceEqual(plain.ToArray()), "Decrypt an authenticated preview");
        await RejectAsync(() => Open(data, false), "Never use preview bytes as an original", check);
        await RejectAsync(() => Open(data[..^1], true), "Reject truncation", check);
        data[^1] ^= 1;
        await RejectAsync(() => Open(data, true), "Never publish a damaged record", check);
    }

    private static void CheckEvents(Action<bool, string> check)
    {
        check(TransferApi.ValidCount(0) && TransferApi.ValidCount(9007199254740991),
            "Allow zero and the largest safe integer for file sizes and event revisions");
        foreach (var value in new[] { -1, 0.5, 9007199254740992, double.NaN, double.PositiveInfinity })
        {
            check(!TransferApi.ValidCount(value), $"Reject invalid file size or event revision {value}");
        }

        var subscription = new EventSubscription("receiver");
        string Frame(string type, int rev, string epoch = "first") =>
            JsonSerializer.Serialize(new { v = 1, type, sub = "receiver", rev, epoch });
        check(subscription.Read(Frame("subscribed", 4)) == ReceiveEvent.Snapshot, "Reconcile on subscription");
        check(subscription.Read(Frame("receive.changed", 4)) == null &&
            subscription.Read(Frame("receive.changed", 2)) == null, "Ignore duplicate and stale revisions");
        check(subscription.Read(Frame("receive.changed", 9)) == ReceiveEvent.Changed, "Reconcile revision gaps");
        check(subscription.Read(Frame("scope.ended", 9)) == ReceiveEvent.Ended, "Stop on the terminal event");
        var reconnect = new EventSubscription("receiver");
        check(reconnect.Read(Frame("subscribed", 0, "next")) == ReceiveEvent.Snapshot,
            "Treat a new epoch as an independent snapshot");
        check(reconnect.Read("{\"v\":1,\"type\":\"error\",\"sub\":\"receiver\",\"code\":\"DENIED\"}") ==
            ReceiveEvent.Offline, "Recheck status after a denied ticket before discarding the invitation");
    }

    private static async Task RejectAsync(Func<Task> action, string description, Action<bool, string> check)
    {
        try
        {
            await action();
        }
        catch (Exception error) when (error is InvalidOperationException or InvalidDataException or UploadError or OperationCanceledException)
        {
            check(true, description);
            return;
        }
        throw new Exception("Expected rejection: " + description);
    }
}

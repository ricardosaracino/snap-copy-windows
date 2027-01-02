using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using SnapCopy;
using Windows.Storage;
using Windows.Web.Http;
using Row = SnapCopy.SelectedFile<Windows.Storage.StorageFile>;

internal static class SenderTests
{
    internal static async Task RunAsync()
    {
        var directory = Directory.CreateTempSubdirectory("SnapCopy-Sender-");
        try
        {
            var folder = await StorageFolder.GetFolderFromPathAsync(directory.FullName);
            foreach (var secure in new[] { false, true })
            {
                await CheckSessionAsync(folder, secure);
            }
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static async Task CheckSessionAsync(StorageFolder folder, bool secure)
    {
        var prefix = secure ? "/secure" : "";
        var key = secure ? new SecureTransfer(Guid.NewGuid(), Encoding.UTF8.GetBytes("local test key")) : null;
        using var filter = new TestFilter();
        using var client = new HttpClient(filter);
        var selection = new FileSelection<StorageFile>();
        var transfer = new Transfer(selection, key, folder, client);
        var names = new Dictionary<Guid, string>();
        var burn = new HashSet<Guid>();
        var receipts = new Dictionary<Guid, bool>();
        var creates = 0;
        var manifests = 0;
        var posts = 0;
        var failDelete = false;
        var failUpload = false;
        var failStatus = false;
        var revoked = false;
        var id = "";
        var first = await MakeRowAsync("first.txt");
        var second = await MakeRowAsync("second.txt");

        filter.Reply = (method, route, auth, body) =>
        {
            if (method == "PUT" && route.StartsWith(prefix + "/transfer/") && !auth)
            {
                creates++;
                id = route.Split('/').Last();
                return (201, JsonSerializer.Serialize(new { writeToken = TestFilter.Token, receiptToken = TestFilter.Reader, expiresAt = TestFilter.Deadline }));
            }

            var path = $"{prefix}/transfer/{id}";
            Check(auth, "Authenticate every sender request after creation.");
            if (secure && method == "PUT" && route == $"{prefix}/manifest/{id}")
            {
                Check(body == key.Manifest, "Use the chosen key to initialize the secure transfer.");
                manifests++;
                return (204, "");
            }

            if (method == "POST" && route == $"{prefix}/upload/{id}")
            {
                posts++;
                if (failUpload) return (413, "");
                var name = Regex.Match(body, "filename=\"?([^\";\r\n]+)").Groups[1].Value;
                var uuid = Guid.NewGuid();
                names.Add(uuid, name);
                if (filter.Burn) burn.Add(uuid);
                return (200, JsonSerializer.Serialize(new { uuid, filename = name, burn = filter.Burn }));
            }

            if (method == "GET" && route == path + "/status")
            {
                Check(!transfer.Editing, "Keep background receipt checks out of edit progress.");
                if (failStatus) return (503, "");
                var files = names.Select(f => new { uuid = f.Key, filename = f.Value, size = 128, burn = burn.Contains(f.Key), expiresAt = TestFilter.Deadline });
                var saved = receipts.Select(r => new { uuid = r.Key, burned = r.Value, savedAt = DateTimeOffset.UtcNow });
                return (200, JsonSerializer.Serialize(new { files, receipts = saved, expiresAt = TestFilter.Deadline }));
            }

            if (method == "PUT" && route == path + "/burn")
            {
                Check(transfer.Editing, "Show progress while updating burn settings.");
                using var json = JsonDocument.Parse(body);
                foreach (var uuid in json.RootElement.GetProperty("fileUuids").EnumerateArray())
                {
                    if (json.RootElement.GetProperty("enabled").GetBoolean()) burn.Add(uuid.GetGuid());
                    else burn.Remove(uuid.GetGuid());
                }
                return (204, "");
            }

            if (method == "DELETE" && route.StartsWith($"{prefix}/upload/{id}/"))
            {
                Check(transfer.Editing, "Show progress while deleting a shared file.");
                if (failDelete) return (503, "");
                Check(names.Remove(Guid.Parse(route.Split('/').Last())), "Delete a published UUID.");
                return (204, "");
            }

            if (method == "DELETE" && route == path)
            {
                Check(transfer.Editing, "Show progress while deleting the entire transfer.");
                revoked = true;
                return (204, "");
            }

            throw new Exception($"Unexpected sender request {method} {route}");
        };

        try
        {
            Check(!transfer.CanShare && transfer.Link == null, "Keep share unavailable before the first verified upload.");
            await transfer.AddAsync([first]);
            var link = transfer.Link;
            Check(link == $"https://snapcopy.cc{prefix}/download/{id}" && first.Status == "Uploaded" && first.Details.Contains("Expires"),
                "Publish the first row and enable sharing without leaving the list.");
            await transfer.AddAsync([first, second]);
            Check(creates == 1 && posts == 2 && manifests == (secure ? 1 : 0) && transfer.Link == link && selection.Count == 2,
                "Append to one link without uploading existing rows twice or creating another manifest.");
            Check(selection.Files[0] == first && second.Status == "Uploaded" && transfer.Summary.Uploads == "2 of 2 files uploaded · ",
                "Keep the preview objects and aggregate the two batches.");
            if (secure)
            {
                Check(names.Values.All(SecureTransfer.ValidEncryptedName) && key.DecryptName(names[second.Remote.Id]) == second.Name,
                    "Use the same Secure Copy key for later additions.");
            }

            await transfer.SetBurnAsync(selection.Files, true);
            Check(first.Burn && second.Burn && burn.Count == 2, "Burn all updates both original rows.");
            await transfer.SetBurnAsync([first], false);
            Check(!first.Burn && second.Burn && !transfer.Editing, "Clear progress after updating a single burn setting.");
            failDelete = true;
            await transfer.RemoveAsync(first);
            Check(!transfer.Editing, "Clear progress after a failed deletion.");
            Check(selection.Count == 2 && first.Error != null && first.CanRemove, "Retain the row with a retryable error when deletion fails.");
            failDelete = false;
            await transfer.RemoveAsync(first);
            Check(selection.Files.Single() == second && names.Keys.Single() == second.Remote.Id && transfer.Link == link &&
                    transfer.Summary.Uploads == "1 of 1 file uploaded · " && await File.ReadAllTextAsync(first.File.Path) == first.Name,
                "Remove only the server copy and update the list and totals without deleting the local original.");

            failUpload = true;
            var failed = await MakeRowAsync("failed.txt");
            await transfer.AddAsync([failed]);
            Check(failed.Status == "Failed" && failed.Error != null && transfer.Failed == 1 && transfer.Link == link,
                "Show failures on the affected row without losing the existing link.");
            await transfer.RemoveAsync(failed);
            Check(transfer.Failed == 0 && names.Count == 1, "Clearing an unpublished row makes no delete request.");
            failUpload = false;
            failStatus = true;
            await transfer.RefreshAsync();
            Check(transfer.Error != null && selection.Files.Single() == second && transfer.Link == link,
                "Keep a confirmed row and its deadline through a temporary status outage.");
            failStatus = false;
            receipts.Add(second.Remote.Id, true);
            names.Remove(second.Remote.Id);
            await transfer.RefreshAsync();
            Check(selection.Count == 0 && transfer.Error == null && transfer.Link == null &&
                    transfer.Summary.Receipts == " · 1 transferred · 1 burned", "Hide the QR when only burned files remain.");
            var replacement = await MakeRowAsync("first.txt");
            var extra = await MakeRowAsync("extra.txt");
            var sharedDuringUpload = false;
            transfer.Changed += CheckEarlyLink;
            await transfer.AddAsync([replacement, extra]);
            transfer.Changed -= CheckEarlyLink;
            Check(sharedDuringUpload, "Enable the original link after the first verified file while later files are uploading.");
            await transfer.RemoveAsync(extra);
            Check(transfer.Link == link && creates == 1 && replacement.Remote.Id != first.Remote.Id, "Reuse the open link after the list empties.");
            var interrupted = await MakeRowAsync("interrupted.txt");
            var later = await MakeRowAsync("later.txt");
            var removed = await MakeRowAsync("removed.txt");
            var beforePause = posts;
            var pause = true;
            var removePending = false;
            var editedWhilePaused = false;
            transfer.Changed += OnStateChanged;
            await transfer.AddAsync([interrupted, removed]).WaitAsync(TimeSpan.FromSeconds(20));
            transfer.Changed -= OnStateChanged;
            Check(editedWhilePaused && burn.Contains(replacement.Remote.Id),
                "Apply changes to an earlier upload without resuming the paused file.");
            Check(!pause && removePending && !transfer.Paused && !transfer.Uploading && posts == beforePause + 2 &&
                    interrupted.Remote != null && later.Remote != null && removed.Remote == null &&
                    selection.Files.SequenceEqual(new[] { replacement, interrupted, later }) && transfer.Link == link,
                "Resume only the interrupted file, skip removed rows and upload additions to the same transfer.");
            var canceled = await MakeRowAsync("canceled.txt");
            transfer.Changed += StopBatch;
            await transfer.AddAsync([canceled]);
            transfer.Changed -= StopBatch;
            Check(!transfer.Uploading && !selection.Files.Contains(canceled) && transfer.Link == link && names.Count == 3,
                "Cancel only the pending upload and keep previous shared files available.");

            void CheckEarlyLink()
            {
                sharedDuringUpload |= transfer.Uploading && extra.Remote == null && transfer.Link == link;
            }

            void OnStateChanged()
            {
                if (pause && interrupted.Phase == UploadPhase.Uploading)
                {
                    pause = false;
                    transfer.TogglePause();
                }
                else if (!removePending && transfer.Paused)
                {
                    removePending = true;
                    _ = transfer.RemoveAsync(removed);
                    _ = transfer.AddAsync([later]);
                    _ = transfer.SetBurnAsync([replacement], true);
                }
                else if (transfer.Paused && replacement.Burn && !editedWhilePaused)
                {
                    editedWhilePaused = true;
                    transfer.TogglePause();
                }
            }

            void StopBatch()
            {
                if (transfer.Uploading && !transfer.BatchFinished.IsCancellationRequested) transfer.CancelUpload();
            }

            await transfer.DeleteAllAsync();
            Check(!transfer.Editing, "Clear progress after deleting the entire transfer.");
            Check(revoked && transfer.Ended && selection.Count == 0 && transfer.Link == null && !transfer.HasLink, "Delete all revokes the transfer and clears the list.");
            await RejectsAsync<InvalidOperationException>(() => transfer.AddAsync([first]), "Never upload to a revoked link.");
        }
        finally
        {
            await transfer.CloseAsync();
        }

        async Task<Row> MakeRowAsync(string name)
        {
            var path = Path.Combine(folder.Path, name);
            await File.WriteAllTextAsync(path, name);
            var file = await StorageFile.GetFileFromPathAsync(path);
            return new Row(file, name, (ulong)name.Length, DateTimeOffset.UnixEpoch);
        }
    }
}

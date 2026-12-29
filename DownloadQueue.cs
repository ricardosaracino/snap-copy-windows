using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

namespace SnapCopy {
    // Individual clicks and bulk downloads share a single concurrency limit and one entry per file.
    internal sealed class DownloadQueue<T> : IDisposable {

        private readonly CancellationTokenSource _cancel = new CancellationTokenSource();
        private readonly SemaphoreSlim _slots;
        private readonly ConcurrentDictionary<T, bool> _requests = new ConcurrentDictionary<T, bool>();

        internal bool Sequential { get; }
        internal bool Empty => _requests.IsEmpty;
        internal CancellationToken Token => _cancel.Token;

        internal DownloadQueue(bool sequential) {

            Sequential = sequential;
            _slots = new SemaphoreSlim(sequential ? 1 : 3);
        }

        internal bool Contains(T item) => _requests.ContainsKey(item);

        internal async Task SaveAsync(T item, bool individual, Func<T, bool> selected, Func<T, Task> save) {

            if (!_requests.TryAdd(item, individual)) {
                // An explicit click still applies if the user later clears this queued checkbox.
                if (individual) {
                    _requests.TryUpdate(item, true, false);
                }

                return;
            }

            try {

                await _slots.WaitAsync(Token);

                try {

                    if (!Token.IsCancellationRequested && (_requests[item] || selected(item))) {
                        await save(item);
                    }

                } finally {

                    _slots.Release();
                }

            } catch (OperationCanceledException) when (Token.IsCancellationRequested) {
                // Cancel also releases files still waiting for a slot.
            } finally {

                _requests.TryRemove(item, out _);
            }
        }

        internal void Cancel() => _cancel.Cancel();

        public void Dispose() {

            _slots.Dispose();
            _cancel.Dispose();
        }
    }
}

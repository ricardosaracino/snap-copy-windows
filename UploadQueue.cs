using System;
using System.Threading;
using System.Threading.Tasks;

namespace SnapCopy {
    internal sealed class UploadQueue {

        private CancellationTokenSource _current;

        internal void Cancel() => _current?.Cancel();

        internal async Task<bool> RunAsync(int count, Func<int, CancellationToken, Task> upload,
            Func<Task<bool>> askToContinue, CancellationToken closed) {

            var next = 0;

            while (next < count) {
                using (var run = CancellationTokenSource.CreateLinkedTokenSource(closed)) {
                    _current = run;

                    try {

                        while (next < count) {
                            run.Token.ThrowIfCancellationRequested();
                            await upload(next, run.Token);
                            next++;
                        }

                    } catch (OperationCanceledException) when (run.IsCancellationRequested && !closed.IsCancellationRequested) {

                        // Cleanup for the interrupted file has finished. Only unconfirmed work is repeated.
                        if (!await askToContinue()) {
                            return false;
                        }

                    } finally {

                        _current = null;
                    }
                }
            }

            return true;
        }
    }
}

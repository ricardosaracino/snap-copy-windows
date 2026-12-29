using System;
using System.Threading;
using System.Threading.Tasks;

namespace SnapCopy {
    internal sealed class UploadQueue {

        private CancellationTokenSource _current;
        private TaskCompletionSource<bool> _resume;

        internal bool Paused => _resume != null;

        internal void Pause() {

            if (Paused) {
                return;
            }

            _resume = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _current?.Cancel();
        }

        internal void Resume() {

            var resume = _resume;
            _resume = null;
            resume?.TrySetResult(true);
        }

        internal async Task RunAsync(int count, Func<int, CancellationToken, Task> upload,
            Action resetAttempt, CancellationToken closed) {

            var next = 0;

            try {

                while (next < count) {
                    await WaitForResumeAsync(closed);

                    using (var run = CancellationTokenSource.CreateLinkedTokenSource(closed)) {
                        _current = run;

                        try {

                            while (next < count) {
                                run.Token.ThrowIfCancellationRequested();
                                await upload(next, run.Token);
                                next++;
                            }

                        } catch (OperationCanceledException) when (run.IsCancellationRequested && !closed.IsCancellationRequested) {

                            // The interrupted file has finished cleanup. Only that file needs a fresh attempt.
                            resetAttempt();

                        } finally {

                            _current = null;
                        }
                    }
                }

            } finally {

                _resume = null;
            }
        }

        private async Task WaitForResumeAsync(CancellationToken closed) {

            while (_resume != null) {
                var pause = _resume;

                using (closed.Register(() => pause.TrySetCanceled())) {
                    await pause.Task;
                }
            }
        }
    }
}

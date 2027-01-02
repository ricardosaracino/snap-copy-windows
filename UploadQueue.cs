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

            _resume = NewSignal();
            _current?.Cancel();
        }

        private static TaskCompletionSource<bool> NewSignal() =>
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        internal void Resume() => SignalWhilePaused(resume: true);

        internal void SignalWhilePaused(bool resume = false) {

            var waiting = _resume;
            if (waiting == null) {
                return;
            }

            // Wake the queue for sender edits while keeping the file paused until Resume.
            _resume = resume ? null : NewSignal();
            waiting.TrySetResult(resume);
        }

        internal async Task RunAsync(int count, Func<int, CancellationToken, Task> upload,
            Action resetAttempt, CancellationToken closed, Func<Task> whilePaused = null) {

            var next = 0;

            try {

                while (next < count) {
                    await WaitForResumeAsync(closed, whilePaused);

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

        private async Task WaitForResumeAsync(CancellationToken closed, Func<Task> whilePaused) {

            while (_resume != null) {
                var pause = _resume;

                using (closed.Register(() => pause.TrySetCanceled())) {
                    if (whilePaused != null && !closed.IsCancellationRequested) {
                        await whilePaused();
                    }

                    await pause.Task;
                }
            }
        }
    }
}

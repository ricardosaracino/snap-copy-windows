using System;
using System.Threading.Tasks;

namespace SnapCopy {
    internal static class UploadRetry {

        // A fresh stream and request must be created by upload for each attempt.
        // Returning the final error lets the caller continue with the next file.
        // Reset in-flight progress only after a failed attempt has finished cleanup.
        internal static async Task<Exception> RunAsync(Func<int, Task> upload, Action onAttemptFailed = null,
            Func<Exception, bool> shouldRetry = null) {

            for (var attempt = 0; ; attempt++) {
                try {

                    await upload(attempt);

                    return null;

                } catch (OperationCanceledException) {

                    throw;

                } catch (Exception error) {

                    onAttemptFailed?.Invoke();

                    if (attempt == 1 || shouldRetry?.Invoke(error) == false) {
                        return error;
                    }
                }
            }
        }
    }
}

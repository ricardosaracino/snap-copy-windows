using System;
using System.Threading.Tasks;

namespace SnapCopy
{
    internal static class UploadRetry
    {
        // A fresh stream and request must be created by upload for each attempt.
        // Returning the final error lets the caller continue with the next file.
        // Reset in-flight progress only after a failed attempt has finished cleanup.
        internal static async Task<Exception> RunAsync(Func<int, Task> upload, Action onAttemptFailed = null)
        {
            try
            {
                await upload(0);
            }
            catch (Exception)
            {
                onAttemptFailed?.Invoke();
                try
                {
                    await upload(1);
                }
                catch (Exception error)
                {
                    onAttemptFailed?.Invoke();
                    return error;
                }
            }

            return null;
        }
    }
}

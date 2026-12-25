namespace ML.WinForms.Operations
{
    /// <summary>
    /// the form can stop waiting immediately
    /// </summary>
    internal sealed class BackgroundOperation<T> where T : class
    {
        private Task _worker = Task.CompletedTask;

        internal bool IsFinishing => !_worker.IsCompleted;

        // only the form thread starts requests. The worker never needs the form thread to finish
        internal Task<T?> RunAsync(Func<CancellationToken, T> operation, CancellationToken token)
        {
            if (token.IsCancellationRequested)
                return Task.FromResult<T?>(null);

            var reply = new TaskCompletionSource<T?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var stop = new CancellationTokenSource();
            Task callbacks = Task.CompletedTask;

            // complete the task the form awaits directly, even when ML.NET occupies the thread pool
            var registration = token.Register(() =>
            {
                callbacks = stop.CancelAsync();
                reply.TrySetResult(null);
            });

            var previous = _worker;
            _worker = Task.Run(async () =>
            {
                try
                {
                    await previous.ConfigureAwait(false);
                    if (token.IsCancellationRequested)
                    {
                        reply.TrySetResult(null);
                        return;
                    }

                    var result = operation(stop.Token);
                    reply.TrySetResult(token.IsCancellationRequested ? null : result);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    // handle cooperative cancellation on the thread that ran the operation
                    reply.TrySetResult(null);
                }
                catch (Exception error)
                {
                    // only the active request can report an error to the form
                    if (token.IsCancellationRequested)
                        reply.TrySetResult(null);
                    else
                        reply.TrySetException(error);
                }
                finally
                {
                    // synchronous fit can outlive the form's request and its cancellation source
                    await registration.DisposeAsync().ConfigureAwait(false);
                    await callbacks.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                    stop.Dispose();
                }
            });
            return reply.Task;
        }
    }
}

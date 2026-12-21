namespace Havit.Blazor.Components.Web;

/// <summary>
/// Debouncer helps you to debounce asynchronous actions.
/// You can use it in your callbacks to prevent multiple calls of the same action in a short period of time.
/// </summary>
public class Debouncer : IDisposable
{
	private CancellationTokenSource _debounceCancellationTokenSource = null;
	private bool _disposed;

	/// <summary>
	/// Starts the debouncing.
	/// </summary>
	/// <param name="millisecondsDelay">The delay in milliseconds for debouncing.</param>
	/// <param name="actionAsync">The asynchronous action to be executed. The <see cref="CancellationToken"/> gets canceled if the method is called again.</param>
	public async Task DebounceAsync(int millisecondsDelay, Func<CancellationToken, Task> actionAsync)
	{
		try
		{
			var previousCancellationTokenSource = _debounceCancellationTokenSource;
			var cancellationTokenSource = _debounceCancellationTokenSource = new CancellationTokenSource();
			// Capture the token before cancelling the previous source: a cancellation callback can reenter DebounceAsync and dispose this source.
			var cancellationToken = cancellationTokenSource.Token;
			if (previousCancellationTokenSource != null)
			{
#pragma warning disable VSTHRD103 // Call async methods when in an async method
				// TODO Consider CancelAsync() for net8+
				previousCancellationTokenSource.Cancel();
#pragma warning restore VSTHRD103 // Call async methods when in an async method
				previousCancellationTokenSource.Dispose();
			}

			await Task.Delay(millisecondsDelay, cancellationToken);
			cancellationToken.ThrowIfCancellationRequested();

			await actionAsync(cancellationToken);
		}
		catch (OperationCanceledException)
		{
			// NOOP
		}
	}

	protected virtual void Dispose(bool disposing)
	{
		if (!_disposed)
		{
			if (disposing)
			{
				if (_debounceCancellationTokenSource != null)
				{
					_debounceCancellationTokenSource?.Cancel();
					_debounceCancellationTokenSource?.Dispose();
				}
			}

			_disposed = true;
		}
	}

	public void Dispose()
	{
		Dispose(disposing: true);
	}
}

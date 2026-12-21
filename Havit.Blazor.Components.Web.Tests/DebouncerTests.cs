using System.Threading;

namespace Havit.Blazor.Components.Web.Tests;

public class DebouncerTests
{
	[Fact]
	public async Task DebounceAsync_ActionThrowsOperationCanceledException_DoesNotPropagate()
	{
		// Arrange
		using var debouncer = new Debouncer();

		// Act + Assert
		await debouncer.DebounceAsync(1, _ => throw new OperationCanceledException("canceled"));
	}

	[Fact]
	public async Task DebounceAsync_SecondCallBeforeFirstContinuation_FirstActionDoesNotRun()
	{
		// Arrange
		var previousContext = SynchronizationContext.Current;
		var context = new QueuedSynchronizationContext();
		SynchronizationContext.SetSynchronizationContext(context);
		try
		{
			using var debouncer = new Debouncer();
			var firstActionRuns = 0;
			var secondActionRuns = 0;

			// Act
			var first = debouncer.DebounceAsync(1, _ =>
			{
				firstActionRuns++;
				return Task.CompletedTask;
			});
			Assert.True(context.WaitForQueued(5_000)); // wait for the delay continuation to be queued
			var second = debouncer.DebounceAsync(10_000, _ =>
			{
				secondActionRuns++;
				return Task.CompletedTask;
			});
			context.Pump();

			// Assert
			Assert.Equal(0, firstActionRuns);

			debouncer.Dispose();
			Assert.True(context.WaitForQueued(5_000)); // wait for the cancellation continuation to be queued
			context.Pump();
			await first;
			await second;
			Assert.Equal(0, secondActionRuns);
		}
		finally
		{
			SynchronizationContext.SetSynchronizationContext(previousContext);
		}
	}

	[Fact]
	public async Task DebounceAsync_DisposedBeforeContinuation_DoesNotThrow()
	{
		// Arrange
		var previousContext = SynchronizationContext.Current;
		var context = new QueuedSynchronizationContext();
		SynchronizationContext.SetSynchronizationContext(context);
		try
		{
			var debouncer = new Debouncer();
			var actionRan = false;
			var task = debouncer.DebounceAsync(1, _ =>
			{
				actionRan = true;
				return Task.CompletedTask;
			});
			Assert.True(context.WaitForQueued(5_000)); // wait for the delay continuation to be queued

			// Act
			debouncer.Dispose();
			context.Pump();

			// Assert
			await task;
			Assert.False(actionRan);
		}
		finally
		{
			SynchronizationContext.SetSynchronizationContext(previousContext);
		}
	}

	[Fact]
	public async Task DebounceAsync_CancellationCallbackReentersDebounceAsync_OuterCallIsCanceledNotFaulted()
	{
		// Arrange
		using var debouncer = new Debouncer();
		Task nested = null;
		await debouncer.DebounceAsync(1, token =>
		{
			token.Register(() => nested = debouncer.DebounceAsync(1, _ => Task.CompletedTask));
			return Task.CompletedTask;
		});

		// Act + Assert: the cancellation callback starts a new debounce while the previous call is cancelling.
		await debouncer.DebounceAsync(10_000, _ => Task.CompletedTask);
		Assert.NotNull(nested);
		await nested;
	}

	private sealed class QueuedSynchronizationContext : SynchronizationContext
	{
		private readonly object _sync = new();
		private readonly Queue<(SendOrPostCallback Callback, object State)> _queue = new();
		private readonly SemaphoreSlim _queued = new(0);

		public override void Post(SendOrPostCallback d, object state)
		{
			lock (_sync)
			{
				_queue.Enqueue((d, state));
			}
			_queued.Release();
		}

		public override void Send(SendOrPostCallback d, object state)
		{
			d(state);
		}

		public bool WaitForQueued(int millisecondsTimeout) => _queued.Wait(millisecondsTimeout);

		public void Pump()
		{
			while (true)
			{
				(SendOrPostCallback Callback, object State) item;
				lock (_sync)
				{
					if (_queue.Count == 0)
					{
						return;
					}
					item = _queue.Dequeue();
				}
				item.Callback(item.State);
			}
		}
	}
}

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
			Thread.Sleep(50); // let the first delay complete and queue its continuation
			var second = debouncer.DebounceAsync(10_000, _ =>
			{
				secondActionRuns++;
				return Task.CompletedTask;
			});
			context.Pump();

			// Assert
			Assert.Equal(0, firstActionRuns);

			debouncer.Dispose();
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
			Thread.Sleep(50); // let the delay complete and queue its continuation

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

	private sealed class QueuedSynchronizationContext : SynchronizationContext
	{
		private readonly Queue<(SendOrPostCallback Callback, object State)> _queue = new();

		public override void Post(SendOrPostCallback d, object state)
		{
			_queue.Enqueue((d, state));
		}

		public override void Send(SendOrPostCallback d, object state)
		{
			d(state);
		}

		public void Pump()
		{
			while (_queue.Count > 0)
			{
				var (callback, state) = _queue.Dequeue();
				callback(state);
			}
		}
	}
}

using Grpc.Core;
using Havit.Blazor.Grpc.Client.ServerExceptions;
using Havit.Blazor.Grpc.Core.RateLimiting;
using Microsoft.Extensions.Logging.Abstractions;

namespace Havit.Blazor.Grpc.Client.Tests.ServerExceptions;

public class ServerExceptionsGrpcClientInterceptorTests
{
	[Fact]
	public async Task ServerExceptionsGrpcClientInterceptor_HandleResponseAsync_ResourceExhaustedWithRateLimitedMarker_ThrowsOperationFailedException()
	{
		// Arrange
		var operationFailedListener = new RecordingOperationFailedExceptionGrpcClientListener();
		var serverExceptionListener = new RecordingServerExceptionGrpcClientListener();
		var sut = CreateInterceptor(operationFailedListener, serverExceptionListener);
		var trailers = new Metadata { { GrpcRateLimitingConstants.RateLimitedMetadataKey, GrpcRateLimitingConstants.RateLimitedMetadataValue } };
		var rpcException = new RpcException(new Status(StatusCode.ResourceExhausted, "Too many requests."), trailers);

		// Act
		var exception = await Assert.ThrowsAsync<OperationFailedException>(() => sut.HandleResponseAsync(Task.FromException<object>(rpcException)));

		// Assert
		Assert.Equal("Too many requests.", exception.Message);
		Assert.Equal(["Too many requests."], operationFailedListener.Messages);
		Assert.Empty(serverExceptionListener.Exceptions);
	}

	[Fact]
	public async Task ServerExceptionsGrpcClientInterceptor_HandleResponseAsync_ResourceExhaustedWithoutRateLimitedMarker_RethrowsRpcException()
	{
		// Arrange
		var operationFailedListener = new RecordingOperationFailedExceptionGrpcClientListener();
		var serverExceptionListener = new RecordingServerExceptionGrpcClientListener();
		var sut = CreateInterceptor(operationFailedListener, serverExceptionListener);
		var rpcException = new RpcException(new Status(StatusCode.ResourceExhausted, "Received message exceeds the maximum configured message size."));

		// Act
		var exception = await Assert.ThrowsAsync<RpcException>(() => sut.HandleResponseAsync(Task.FromException<object>(rpcException)));

		// Assert
		Assert.Same(rpcException, exception);
		Assert.Empty(operationFailedListener.Messages);
		Assert.Equal([rpcException], serverExceptionListener.Exceptions);
	}

	[Fact]
	public async Task ServerExceptionsGrpcClientInterceptor_HandleResponseAsync_FailedPrecondition_ThrowsOperationFailedException()
	{
		// Arrange
		var operationFailedListener = new RecordingOperationFailedExceptionGrpcClientListener();
		var sut = CreateInterceptor(operationFailedListener, new RecordingServerExceptionGrpcClientListener());
		var rpcException = new RpcException(new Status(StatusCode.FailedPrecondition, "Operation failed."));

		// Act
		var exception = await Assert.ThrowsAsync<OperationFailedException>(() => sut.HandleResponseAsync(Task.FromException<object>(rpcException)));

		// Assert
		Assert.Equal("Operation failed.", exception.Message);
		Assert.Equal(["Operation failed."], operationFailedListener.Messages);
	}

	private static ServerExceptionsGrpcClientInterceptor CreateInterceptor(IOperationFailedExceptionGrpcClientListener operationFailedListener, IServerExceptionGrpcClientListener serverExceptionListener)
	{
		return new ServerExceptionsGrpcClientInterceptor([operationFailedListener], [serverExceptionListener], NullLogger<ServerExceptionsGrpcClientInterceptor>.Instance);
	}

	private class RecordingOperationFailedExceptionGrpcClientListener : IOperationFailedExceptionGrpcClientListener
	{
		public List<string> Messages { get; } = new List<string>();

		public Task ProcessAsync(string errorMessage)
		{
			Messages.Add(errorMessage);
			return Task.CompletedTask;
		}
	}

	private class RecordingServerExceptionGrpcClientListener : IServerExceptionGrpcClientListener
	{
		public List<RpcException> Exceptions { get; } = new List<RpcException>();

		public Task ProcessExceptionAsync(RpcException e)
		{
			Exceptions.Add(e);
			return Task.CompletedTask;
		}
	}
}

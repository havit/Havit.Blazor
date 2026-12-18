namespace Havit.Blazor.Grpc.Core.RateLimiting;

/// <summary>
/// Constants shared by the server and the client for rate-limited gRPC calls.
/// </summary>
public static class GrpcRateLimitingConstants
{
	/// <summary>
	/// Response metadata (header) marking a <c>ResourceExhausted</c> status written by the rate-limiter rejection
	/// (<c>OnRejectedContextGrpcExtensions.TryWriteGrpcRejection</c> in Havit.Blazor.Grpc.Server).
	/// The client turns such a status into an <c>OperationFailedException</c>.
	/// Other <c>ResourceExhausted</c> sources (e.g. a message exceeding the maximum configured size) do not carry it.
	/// </summary>
	public const string RateLimitedMetadataKey = "hx-rate-limited";

	/// <summary>
	/// Value of the <see cref="RateLimitedMetadataKey"/> metadata.
	/// </summary>
	public const string RateLimitedMetadataValue = "true";
}

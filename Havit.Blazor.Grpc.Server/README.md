# Havit.Blazor.Grpc.Server

Server-side gRPC support of the HAVIT Blazor stack (code-first gRPC facades with protobuf-net.Grpc, gRPC-Web for Blazor WebAssembly).
The client side is in `Havit.Blazor.Grpc.Client`.

## Rate limiting

Facades can be rate limited with the standard ASP.NET Core rate limiter (`Microsoft.AspNetCore.RateLimiting`).
Put `[EnableRateLimiting("policy")]` on the method (or class) of the implementing facade class, the same way as `[Authorize]`; it ends up in the endpoint metadata.

By default, the rate limiter rejects a request with a plain HTTP `429` response, which `Grpc.Net.Client` reports as `StatusCode.Unavailable`, so the Blazor client would think the server is down.
Use `TryWriteGrpcRejection` in `RateLimiterOptions.OnRejected` instead: for gRPC requests, it writes a gRPC status `ResourceExhausted` with a (localized) message,
and `Havit.Blazor.Grpc.Client` turns it into an `OperationFailedException` with the message (and passes the message to `IOperationFailedExceptionGrpcClientListener`, e.g. an `HxMessenger` toast), exactly as if the facade threw `OperationFailedException`.

Server (`Program.cs` / `Startup.cs`):

```csharp
services.AddRateLimiter(options =>
{
	options.AddPolicy("external-api", httpContext => RateLimitPartition.GetFixedWindowLimiter(
		partitionKey: httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
		_ => new FixedWindowRateLimiterOptions { PermitLimit = 2, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

	options.OnRejected = async (context, cancellationToken) =>
	{
		// gRPC call -> ResourceExhausted with a localized message (OperationFailedException on the client)
		if (context.TryWriteGrpcRejection(services => services.GetRequiredService<IGlobalLocalizer>().TooManyRequests))
		{
			return;
		}

		// everything else (MVC, API, ...) stays as before
		context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
		await context.HttpContext.Response.WriteAsync("Too many requests.", cancellationToken);
	};
});

// ...
app.UseRateLimiter();
app.UseGrpcWeb(new GrpcWebOptions { DefaultEnabled = true });
app.MapGrpcServicesByApiContractAttributes(typeof(IMyFacade).Assembly, endpoint => endpoint.RequireAuthorization());
```

Facade (the implementing class):

```csharp
[Service]
[Authorize(Roles = nameof(Role.Administrator))]
public class BankAccountFacade : IBankAccountFacade
{
	[EnableRateLimiting("external-api")]
	public async Task<BankApiConnectionTestResult> TestBankAccountApiConnectionAsync(BankAccountIdDto request, CancellationToken cancellationToken = default)
	{
		// calls the bank's API
	}
}
```

Client (Blazor WebAssembly): nothing to do. Over the limit, the user gets the message and the caller gets `OperationFailedException`:

```csharp
try
{
	var result = await BankAccountFacade.TestBankAccountApiConnectionAsync(Dto.FromValue(bankAccountId));
}
catch (OperationFailedException)
{
	// optional: the message has already been shown by the listener
}
```

Details:
- The response is a trailers-only gRPC response: HTTP `429`, `grpc-status: 8` (`ResourceExhausted`), a percent-encoded `grpc-message`, the `hx-rate-limited: true` marker
  and `grpc-retry-pushback-ms` when the limiter provides a retry-after value. gRPC clients read the gRPC status from the headers before they look at the HTTP status.
- The client handles only `ResourceExhausted` with the `hx-rate-limited` marker; other `ResourceExhausted` errors (e.g. a message exceeding the maximum configured size) stay `RpcException`.
- The message factory runs in the culture of the client (`hx-culture` request header), because `OnRejected` runs before the gRPC pipeline.
- The order of `UseGrpcWeb()` and `UseRateLimiter()` does not matter.
- Cross-origin clients (the WebAssembly app served from another origin than the API): the browser exposes only the response headers the CORS policy lists, so the policy must expose `hx-rate-limited` (and `grpc-retry-pushback-ms` if used) besides `grpc-status` and `grpc-message`, e.g. `.WithExposedHeaders("grpc-status", "grpc-message", "hx-rate-limited", "grpc-retry-pushback-ms")`, and `UseCors()` must run before `UseRateLimiter()`, so that the rejection gets the CORS headers. Otherwise the client gets an `RpcException` instead of `OperationFailedException`. Same-origin apps (the usual hosted Blazor WebAssembly) need nothing.
- `TryWriteGrpcRejection` returns `false` for non-gRPC requests, so the application keeps its own handling.
- Do not add `ResourceExhausted` to the retryable status codes of the client retry policy: `Grpc.Net.Client` uses it for oversized messages too.

using System.Globalization;
using System.Text;
using System.Threading.RateLimiting;
using Havit.Blazor.Grpc.Core.RateLimiting;
using Havit.Diagnostics.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;

namespace Havit.Blazor.Grpc.Server;

/// <summary>
/// Extension methods for <see cref="OnRejectedContext"/> (ASP.NET Core rate limiting).
/// </summary>
public static class OnRejectedContextGrpcExtensions
{
	private const string GrpcContentTypePrefix = "application/grpc";
	private const string CultureHeaderName = "hx-culture";

	/// <summary>
	/// For a gRPC request (<c>application/grpc</c>, <c>application/grpc-web</c>, <c>application/grpc-web-text</c>),
	/// writes the rate-limiter rejection as a trailers-only gRPC response with status <c>ResourceExhausted</c> and the message
	/// created by <paramref name="messageFactory"/>, so that the client does not see the HTTP 429 response as <c>Unavailable</c>.
	/// Havit.Blazor.Grpc.Client turns such a response into an <c>OperationFailedException</c> with the message.
	/// Use it in <see cref="RateLimiterOptions.OnRejected"/>.
	/// </summary>
	/// <remarks>
	/// <list type="bullet">
	/// <item>The HTTP status code is <c>429 Too Many Requests</c>; gRPC clients read the gRPC status from the <c>grpc-status</c> response header first.</item>
	/// <item>The response carries the <c>hx-rate-limited: true</c> metadata (see <see cref="GrpcRateLimitingConstants"/>)
	/// and <c>grpc-retry-pushback-ms</c> when the lease provides <see cref="MetadataName.RetryAfter"/>.</item>
	/// <item>The <paramref name="messageFactory"/> runs in the culture from the <c>hx-culture</c> request header (if present and valid),
	/// because <see cref="RateLimiterOptions.OnRejected"/> runs before the gRPC pipeline (and its globalization interceptor).</item>
	/// <item>Works regardless of whether <c>UseGrpcWeb()</c> is registered before or after <c>UseRateLimiter()</c>.</item>
	/// </list>
	/// </remarks>
	/// <param name="context">The rate-limiter rejection context.</param>
	/// <param name="messageFactory">Creates the (localized) message for the user. Receives the request services (<see cref="HttpContext.RequestServices"/>).</param>
	/// <returns>
	/// <c>true</c> if the request is a gRPC request and the rejection was written;
	/// <c>false</c> otherwise (non-gRPC request or the response has already started), so the application can handle the rejection on its own.
	/// </returns>
	public static bool TryWriteGrpcRejection(this OnRejectedContext context, Func<IServiceProvider, string> messageFactory)
	{
		Contract.Requires<ArgumentNullException>(context is not null, nameof(context));
		Contract.Requires<ArgumentNullException>(messageFactory is not null, nameof(messageFactory));

		var httpContext = context.HttpContext;
		var requestContentType = httpContext.Request.ContentType;

		if (!IsGrpcContentType(requestContentType) || httpContext.Response.HasStarted)
		{
			return false;
		}

		string message = CreateMessage(httpContext, messageFactory);

		var response = httpContext.Response;
		response.StatusCode = StatusCodes.Status429TooManyRequests;
		// When UseGrpcWeb() runs before UseRateLimiter(), the request content type has already been changed to application/grpc,
		// and the gRPC-Web middleware changes the response content type back to gRPC-Web when the response starts.
		response.ContentType = requestContentType;
		response.Headers["grpc-status"] = ((int)global::Grpc.Core.StatusCode.ResourceExhausted).ToString(CultureInfo.InvariantCulture);
		response.Headers["grpc-message"] = PercentEncode(message);
		response.Headers[GrpcRateLimitingConstants.RateLimitedMetadataKey] = GrpcRateLimitingConstants.RateLimitedMetadataValue;

		if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter))
		{
			response.Headers["grpc-retry-pushback-ms"] = ((long)Math.Ceiling(retryAfter.TotalMilliseconds)).ToString(CultureInfo.InvariantCulture);
		}

		return true;
	}

	private static bool IsGrpcContentType(string contentType)
	{
		return (contentType != null) && contentType.StartsWith(GrpcContentTypePrefix, StringComparison.OrdinalIgnoreCase);
	}

	private static string CreateMessage(HttpContext httpContext, Func<IServiceProvider, string> messageFactory)
	{
		var originalCulture = CultureInfo.CurrentCulture;
		var originalUICulture = CultureInfo.CurrentUICulture;
		try
		{
			// Same as GlobalizationLocalizationGrpcServerInterceptor, which has not run yet.
			string cultureName = httpContext.Request.Headers[CultureHeaderName].ToString();
			if (!String.IsNullOrWhiteSpace(cultureName))
			{
				try
				{
					var cultureInfo = new CultureInfo(cultureName);
					CultureInfo.CurrentCulture = cultureInfo;
					CultureInfo.CurrentUICulture = cultureInfo;
				}
				catch (CultureNotFoundException)
				{
					// an invalid culture must not break the rejection, the message is created in the current culture
				}
			}

			return messageFactory(httpContext.RequestServices) ?? String.Empty;
		}
		finally
		{
			CultureInfo.CurrentCulture = originalCulture;
			CultureInfo.CurrentUICulture = originalUICulture;
		}
	}

	/// <summary>
	/// Percent-encodes the <c>grpc-message</c> value as required by the gRPC over HTTP/2 protocol:
	/// UTF-8 bytes outside of <c>%x20-%x7E</c> and the percent sign itself are encoded as <c>%XX</c>.
	/// </summary>
	private static string PercentEncode(string value)
	{
		var bytes = Encoding.UTF8.GetBytes(value);
		var result = new StringBuilder(bytes.Length);
		foreach (var b in bytes)
		{
			if ((b < 0x20) || (b > 0x7E) || (b == (byte)'%'))
			{
				result.Append('%').Append(b.ToString("X2", CultureInfo.InvariantCulture));
			}
			else
			{
				result.Append((char)b);
			}
		}
		return result.ToString();
	}
}

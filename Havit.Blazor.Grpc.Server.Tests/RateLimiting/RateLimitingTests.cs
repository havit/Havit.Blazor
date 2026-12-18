using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using Grpc.AspNetCore.Server;
using Grpc.AspNetCore.Web;
using Grpc.Net.Client.Web;
using Havit.AspNetCore.ExceptionMonitoring.Services;
using Havit.Blazor.Grpc.Client;
using Havit.Blazor.Grpc.Client.Infrastructure;
using Havit.Blazor.Grpc.Client.ServerExceptions;
using Havit.Blazor.Grpc.TestContracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Havit.Blazor.Grpc.Server.Tests.RateLimiting;

/// <summary>
/// End-to-end tests (TestServer + gRPC-Web client) of the rate-limiter rejection written by <see cref="OnRejectedContextGrpcExtensions.TryWriteGrpcRejection"/>.
/// </summary>
public class RateLimitingTests
{
	private const string PolicyName = "test-policy";
	private const string EnglishMessage = "Too many requests, try again later.";
	private const string CzechMessage = "Příliš mnoho požadavků, zkuste to později (100 %).";

	[Theory]
	[InlineData(true, GrpcWebMode.GrpcWeb)]
	[InlineData(false, GrpcWebMode.GrpcWeb)]
	[InlineData(true, GrpcWebMode.GrpcWebText)]
	[InlineData(false, GrpcWebMode.GrpcWebText)]
	public async Task TryWriteGrpcRejection_OverLimitCall_ClientGetsOperationFailedExceptionWithLocalizedMessage(bool grpcWebBeforeRateLimiter, GrpcWebMode grpcWebMode)
	{
		// Arrange
		await using var app = await StartServerAsync(grpcWebBeforeRateLimiter);
		var listener = new RecordingOperationFailedExceptionGrpcClientListener();
		await using var clientServices = CreateClientServices(app, grpcWebMode, listener);
		using var scope = clientServices.CreateScope();
		var facade = scope.ServiceProvider.GetRequiredService<ITestFacade>();

		var originalCulture = CultureInfo.CurrentCulture;
		var originalUICulture = CultureInfo.CurrentUICulture;
		try
		{
			// the client sends the culture in the hx-culture header (GlobalizationLocalizationGrpcClientInterceptor)
			CultureInfo.CurrentCulture = new CultureInfo("cs-CZ");
			CultureInfo.CurrentUICulture = new CultureInfo("cs-CZ");

			// the first call is within the limit
			var firstResult = await facade.GetIntFromIntAsync(Dto.FromValue(42), TestContext.Current.CancellationToken);
			Assert.Equal(42, firstResult.Value);

			// Act
			var exception = await Assert.ThrowsAsync<OperationFailedException>(() => facade.GetIntFromIntAsync(Dto.FromValue(43), TestContext.Current.CancellationToken));

			// Assert
			Assert.Equal(CzechMessage, exception.Message);
			Assert.Equal([CzechMessage], listener.Messages);

			// a method without [EnableRateLimiting] is not limited
			var otherResult = await facade.GetDtoWithNestedClassPropertyFromDtoWithNestedClassPropertyAsync(new DtoWithNestedClass { MyProperty = new DtoWithNestedClass.NestedClass { Value = 5 } }, TestContext.Current.CancellationToken);
			Assert.Equal(5, otherResult.MyProperty.Value);
		}
		finally
		{
			CultureInfo.CurrentCulture = originalCulture;
			CultureInfo.CurrentUICulture = originalUICulture;
		}
	}

	[Theory]
	[InlineData(true, "application/grpc-web")]
	[InlineData(false, "application/grpc-web")]
	[InlineData(true, "application/grpc-web+proto")]
	[InlineData(false, "application/grpc-web+proto")]
	[InlineData(true, "application/grpc-web-text")]
	[InlineData(false, "application/grpc-web-text")]
	[InlineData(true, "application/grpc")]
	[InlineData(false, "application/grpc")]
	public async Task TryWriteGrpcRejection_OverLimitCall_WritesTrailersOnlyResponse(bool grpcWebBeforeRateLimiter, string contentType)
	{
		// Arrange
		await using var app = await StartServerAsync(grpcWebBeforeRateLimiter);
		using var httpClient = app.GetTestServer().CreateClient();
		string path = GetRateLimitedEndpointPath(app);

		// the first call is within the limit (its result is not important here)
		using (var firstResponse = await httpClient.SendAsync(CreateGrpcRequest(path, contentType, culture: null), TestContext.Current.CancellationToken))
		{
			Assert.NotEqual(HttpStatusCode.TooManyRequests, firstResponse.StatusCode);
		}

		// Act
		using var response = await httpClient.SendAsync(CreateGrpcRequest(path, contentType, culture: "cs-CZ"), TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
		Assert.Equal(contentType, response.Content.Headers.ContentType?.ToString());
		Assert.Equal("8", GetSingleHeader(response, "grpc-status"));
		string grpcMessage = GetSingleHeader(response, "grpc-message");
		Assert.DoesNotContain(grpcMessage, c => c > 0x7E);
		Assert.Equal(CzechMessage, Uri.UnescapeDataString(grpcMessage));
		Assert.Equal("true", GetSingleHeader(response, "hx-rate-limited"));
		Assert.True(long.Parse(GetSingleHeader(response, "grpc-retry-pushback-ms"), CultureInfo.InvariantCulture) > 0);
		Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)); // trailers-only (no message, no trailers frame)
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task TryWriteGrpcRejection_NonGrpcRequest_ReturnsFalse(bool grpcWebBeforeRateLimiter)
	{
		// Arrange
		await using var app = await StartServerAsync(grpcWebBeforeRateLimiter);
		using var httpClient = app.GetTestServer().CreateClient();
		using (var firstResponse = await httpClient.PostAsync("/plain", content: null, TestContext.Current.CancellationToken))
		{
			Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
		}

		// Act
		using var response = await httpClient.PostAsync("/plain", content: null, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
		Assert.False(response.Headers.Contains("grpc-status"));
		Assert.Equal("non-grpc-fallback", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
	}

	[Fact]
	public void ServiceBinder_GetMetadata_ContainsEnableRateLimitingAttributeFromImplementingClass()
	{
		// Arrange
		var services = new ServiceCollection();
		services.AddScoped<ITestFacade, RateLimitedTestFacade>();
		var binder = new ServiceBinderWithServiceResolutionFromServiceCollection(services);

		// Act
		var rateLimitedMethodMetadata = binder.GetMetadata(typeof(ITestFacade).GetMethod(nameof(ITestFacade.GetIntFromIntAsync)), typeof(ITestFacade), typeof(ITestFacade));
		var otherMethodMetadata = binder.GetMetadata(typeof(ITestFacade).GetMethod(nameof(ITestFacade.GetDtoWithNestedClassPropertyFromDtoWithNestedClassPropertyAsync)), typeof(ITestFacade), typeof(ITestFacade));

		// Assert
		Assert.Equal(PolicyName, Assert.Single(rateLimitedMethodMetadata.OfType<EnableRateLimitingAttribute>()).PolicyName);
		Assert.Empty(otherMethodMetadata.OfType<EnableRateLimitingAttribute>());
	}

	[Fact]
	public async Task MapGrpcServicesByApiContractAttributes_EndpointMetadata_ContainsEnableRateLimitingAttribute()
	{
		// Arrange + Act
		await using var app = await StartServerAsync(grpcWebBeforeRateLimiter: false);

		// Assert
		var rateLimitedEndpoints = GetGrpcEndpoints(app).Where(endpoint => endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>() is not null).ToList();
		var rateLimitedEndpoint = Assert.Single(rateLimitedEndpoints);
		Assert.Equal(PolicyName, rateLimitedEndpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>().PolicyName);
		Assert.EndsWith("/GetIntFromInt", rateLimitedEndpoint.RoutePattern.RawText); // protobuf-net.Grpc removes the Async suffix
	}

	private static async Task<WebApplication> StartServerAsync(bool grpcWebBeforeRateLimiter)
	{
		var builder = WebApplication.CreateBuilder();
		builder.WebHost.UseTestServer();

		builder.Services.AddSingleton<IExceptionMonitoringService, NoOpExceptionMonitoringService>();
		builder.Services.AddSingleton<TestMessages>();
		builder.Services.AddScoped<ITestFacade, RateLimitedTestFacade>();
		builder.Services.AddGrpcServerInfrastructure(typeof(ITestFacade).Assembly);

		builder.Services.AddRateLimiter(options =>
		{
			options.AddFixedWindowLimiter(PolicyName, limiterOptions =>
			{
				limiterOptions.PermitLimit = 1;
				limiterOptions.Window = TimeSpan.FromHours(1);
				limiterOptions.QueueLimit = 0;
			});

			options.OnRejected = async (context, cancellationToken) =>
			{
				if (context.TryWriteGrpcRejection(services => services.GetRequiredService<TestMessages>().TooManyRequests))
				{
					return;
				}

				context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
				await context.HttpContext.Response.WriteAsync("non-grpc-fallback", cancellationToken);
			};
		});

		var app = builder.Build();
		app.UseRouting();
		if (grpcWebBeforeRateLimiter)
		{
			app.UseGrpcWeb(new GrpcWebOptions { DefaultEnabled = true });
			app.UseRateLimiter();
		}
		else
		{
			app.UseRateLimiter();
			app.UseGrpcWeb(new GrpcWebOptions { DefaultEnabled = true });
		}
		app.MapGrpcServicesByApiContractAttributes(typeof(ITestFacade).Assembly);
		app.MapPost("/plain", () => "ok").RequireRateLimiting(PolicyName);

		await app.StartAsync(TestContext.Current.CancellationToken);
		return app;
	}

	private static ServiceProvider CreateClientServices(WebApplication app, GrpcWebMode grpcWebMode, IOperationFailedExceptionGrpcClientListener listener)
	{
		var testServer = app.GetTestServer();

		var services = new ServiceCollection();
		services.AddLogging();
		services.AddSingleton(listener);
		services.AddScoped<IGrpcClientClientUriResolver, FixedGrpcClientClientUriResolver>();
		// registered before AddGrpcClientInfrastructure, which registers the default GrpcWebHandler only if there is none
		services.AddTransient(_ => new GrpcWebHandler(grpcWebMode, testServer.CreateHandler()));
		services.AddGrpcClientInfrastructure(typeof(ITestFacade).Assembly);
		services.AddGrpcClientsByApiContractAttributes(
			typeof(ITestFacade).Assembly,
			configureGrpcClientFactory: (_, options) => options.Address = testServer.BaseAddress);

		return services.BuildServiceProvider();
	}

	private static IEnumerable<RouteEndpoint> GetGrpcEndpoints(WebApplication app)
	{
		return ((IEndpointRouteBuilder)app).DataSources
			.SelectMany(dataSource => dataSource.Endpoints)
			.OfType<RouteEndpoint>()
			.Where(endpoint => endpoint.Metadata.GetMetadata<GrpcMethodMetadata>() is not null);
	}

	private static string GetRateLimitedEndpointPath(WebApplication app)
	{
		return GetGrpcEndpoints(app)
			.Single(endpoint => endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>() is not null)
			.RoutePattern.RawText;
	}

	private static HttpRequestMessage CreateGrpcRequest(string path, string contentType, string culture)
	{
		// a single empty gRPC message frame (compression flag + 4-byte length)
		byte[] frame = [0, 0, 0, 0, 0];
		HttpContent content = contentType.StartsWith("application/grpc-web-text", StringComparison.Ordinal)
			? new StringContent(Convert.ToBase64String(frame))
			: new ByteArrayContent(frame);
		content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);

		var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = content };
		request.Headers.TryAddWithoutValidation("TE", "trailers");
		// as GrpcWebHandler does (the gRPC-Web middleware chooses the response format by the Accept header)
		request.Headers.TryAddWithoutValidation("Accept", contentType);
		if (culture is not null)
		{
			request.Headers.Add("hx-culture", culture);
		}
		return request;
	}

	private static string GetSingleHeader(HttpResponseMessage response, string name)
	{
		Assert.True(response.Headers.TryGetValues(name, out var values), $"Response header '{name}' not found.");
		return Assert.Single(values);
	}

	public class TestMessages
	{
		public string TooManyRequests => CultureInfo.CurrentUICulture.Name == "cs-CZ" ? CzechMessage : EnglishMessage;
	}

	public class RateLimitedTestFacade : ITestFacade
	{
		[EnableRateLimiting(PolicyName)]
		public Task<Dto<int>> GetIntFromIntAsync(Dto<int> input, CancellationToken cancellationToken = default)
		{
			return Task.FromResult(Dto.FromValue(input.Value));
		}

		public Task<DtoWithNestedClass> GetDtoWithNestedClassPropertyFromDtoWithNestedClassPropertyAsync(DtoWithNestedClass input, CancellationToken cancellationToken = default)
		{
			return Task.FromResult(input);
		}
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

	private class FixedGrpcClientClientUriResolver : IGrpcClientClientUriResolver
	{
		public string GetCurrentClientUri() => "https://localhost/test";
	}

	private class NoOpExceptionMonitoringService : IExceptionMonitoringService
	{
		public void HandleException(Exception exception)
		{
			// NOOP
		}

		public void HandleException(Exception exception, HttpContext httpContext)
		{
			// NOOP
		}
	}
}

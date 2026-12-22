namespace Havit.Blazor.E2ETests.HxEChartTests;

public class HxEChart_JSFunc_Tests : TestAppTestBase
{
	// returns the result of the series label formatter of the chart called with { value }, or a description of what is there instead
	private const string CallLabelFormatterScript = """
		([chartId, value]) => {
			const chart = document.getElementById(chartId)?.echart;
			if (!chart) {
				return 'no chart';
			}
			const formatter = chart.getOption().series[0].label.formatter;
			return (typeof formatter === 'function') ? formatter({ value }) : ('formatter: ' + typeof formatter);
		}
		""";

	private async Task WaitForChartAsync(string chartId)
	{
		await Page.WaitForFunctionAsync("chartId => !!document.getElementById(chartId)?.echart", chartId);
	}

	private Task<string> CallLabelFormatterAsync(string chartId, double value)
	{
		return Page.EvaluateAsync<string>(CallLabelFormatterScript, new object[] { chartId, value });
	}

	[Fact]
	public async Task HxEChart_JSFunc_PassesTheFunctionToTheOptions()
	{
		// Arrange & Act
		await NavigateToTestAppAsync("/HxEChart_JSFunc");
		await WaitForChartAsync("chart-jsfunc");
		await WaitForChartAsync("chart-jsfunc-reference");

		// Assert
		Assert.Equal("jsfunc:1.5", await CallLabelFormatterAsync("chart-jsfunc", 1.5));
		Assert.Equal("reference:1.5", await CallLabelFormatterAsync("chart-jsfunc-reference", 1.5));
	}

	[Fact]
	public async Task HxEChart_StrictCsp_RendersChartsWithoutUnsafeEval()
	{
		// Arrange
		await Page.AddInitScriptAsync("""
			window.cspViolations = [];
			document.addEventListener('securitypolicyviolation', e => window.cspViolations.push(e.violatedDirective + ' ' + e.blockedURI));
			""");

		// Act: ?csp sets a strict Content Security Policy without 'unsafe-eval'
		await NavigateToTestAppAsync("/HxEChart_JSFuncReference?csp");
		await WaitForChartAsync("chart-no-function");
		await WaitForChartAsync("chart-jsfunc-reference");
		await WaitForChartAsync("chart-jsfunc-reference-factory");

		// Assert
		Assert.Equal("reference:1.5", await CallLabelFormatterAsync("chart-jsfunc-reference", 1.5));
		Assert.Equal("value: 1.50", await CallLabelFormatterAsync("chart-jsfunc-reference-factory", 1.5));
		Assert.DoesNotContain(await Page.EvaluateAsync<string[]>("() => window.cspViolations"), violation => violation.Contains("eval"));
	}

	[Fact]
	public async Task HxEChart_StrictCsp_RendersChartWithoutFunctions()
	{
		// Arrange & Act: a page which existed before HxEChart.JSFuncReference, with a strict Content Security Policy without 'unsafe-eval'
		await NavigateToTestAppAsync("/HxEChart_Events?csp");

		// Assert
		await Page.WaitForFunctionAsync("() => !!document.querySelector('[id^=\"hx-echart-\"]')?.echart");
	}
}

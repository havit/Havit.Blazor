using Havit.Blazor.Documentation.Services;

namespace Havit.Blazor.Documentation.Tests.Services;

public class ComponentDemosProviderTests
{
	[Fact]
	public void GetComponentDemoResourceNames_GenericComponentMatchesDocumentedSamples()
	{
		var provider = new ComponentDemosProvider();
		var expected = provider.GetComponentDemoResourceNames("HxGrid");

		var resources = provider.GetComponentDemoResourceNames("HxGrid<TItem>");

		Assert.NotEmpty(expected);
		Assert.Equal(expected, resources);
		Assert.Equal(provider.GetComponentDemoFileNames("HxGrid<TItem>"), resources.Select(ComponentDemosProvider.ExtractFileName));
	}
}

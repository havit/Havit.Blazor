namespace Havit.Blazor.E2ETests.HxSearchBoxTests;

public class HxSearchBox_E2E_Tests : TestAppTestBase
{
	[Fact]
	public async Task HxSearchBox_TypeText_ShowsSuggestions()
	{
		// Arrange - navigate to the test page
		await NavigateToTestAppAsync("/HxSearchBox_E2E");

		var input = Page.Locator("input[inputmode='search']");

		// Act - type text to trigger suggestions
		await input.ClickAsync();
		await input.FillAsync("App");

		// Assert - suggestions dropdown should be visible
		var suggestion = Page.Locator(".dropdown-item:has-text('Apple')");
		await Expect(suggestion).ToBeVisibleAsync(new() { Timeout = 5_000 });
	}

	[Fact]
	public async Task HxSearchBox_ClickSuggestion_TriggersAction()
	{
		// Arrange - navigate to the test page
		await NavigateToTestAppAsync("/HxSearchBox_E2E");

		var input = Page.Locator("input[inputmode='search']");
		var selectedItemDisplay = Page.Locator("[data-testid='selected-item']");

		// Act - type to trigger suggestions and click one
		await input.ClickAsync();
		await input.FillAsync("Ban");
		await Page.Locator(".dropdown-item:has-text('Banana')").ClickAsync();

		// Assert - the OnItemSelected callback should have been called with the selected item
		await Expect(selectedItemDisplay).ToHaveTextAsync("Banana");
	}

	[Fact]
	public async Task HxSearchBox_PressEnter_TriggersFreeTextSearch()
	{
		// Arrange - navigate to the test page
		await NavigateToTestAppAsync("/HxSearchBox_E2E");

		var input = Page.Locator("input[inputmode='search']");
		var textQueryTriggeredDisplay = Page.Locator("[data-testid='text-query-triggered']");

		// Act - type text and press Enter
		await input.ClickAsync();
		await input.FillAsync("Cherry search");
		await input.PressAsync("Enter");

		// Assert - the OnTextQueryTriggered callback should have been fired with the typed text
		await Expect(textQueryTriggeredDisplay).ToHaveTextAsync("Cherry search");
	}

	[Fact]
	public async Task HxSearchBox_ClickClear_ResetsInput()
	{
		// Arrange - navigate to the test page
		await NavigateToTestAppAsync("/HxSearchBox_E2E");

		var input = Page.Locator("input[inputmode='search']");
		var currentTextQueryDisplay = Page.Locator("[data-testid='current-text-query']");

		// Act - type text so that the clear button appears, then click it
		await input.ClickAsync();
		await input.FillAsync("Apple");

		// Wait for the clear button to appear
		var clearButton = Page.Locator(".hx-search-box-input-icon-end[role='button']");
		await Expect(clearButton).ToBeVisibleAsync(new() { Timeout = 5_000 });

		await clearButton.ClickAsync();

		// Assert - the input should be cleared
		await Expect(input).ToHaveValueAsync("");
		await Expect(currentTextQueryDisplay).ToHaveTextAsync("");
	}

	[Fact]
	public async Task HxSearchBox_ClickIntoFocusedInput_KeepsSuggestionsOpen()
	{
		// Arrange - show suggestions, then move the focus away so that they close
		await NavigateToTestAppAsync("/HxSearchBox_E2E");

		var input = Page.Locator("input[inputmode='search']");
		var suggestion = Page.Locator(".dropdown-item:has-text('Apple')");

		await input.ClickAsync();
		await input.FillAsync("App");
		await Expect(suggestion).ToBeVisibleAsync(new() { Timeout = 5_000 });

		await Page.Mouse.ClickAsync(1200, 700); // an empty spot, the open suggestions cover the elements below the input
		await Expect(suggestion).ToBeHiddenAsync();

		// Focus without a click (as from the keyboard) opens the suggestions
		await input.FocusAsync();
		await Expect(suggestion).ToBeVisibleAsync(new() { Timeout = 5_000 });

		// Act - click into the already focused input
		await input.ClickAsync();
		await Page.WaitForTimeoutAsync(500);

		// Assert - the suggestions stay open (#1960)
		await Expect(suggestion).ToBeVisibleAsync();

		// ...and the next hide is not cancelled
		await input.PressAsync("Escape");
		await Expect(suggestion).ToBeHiddenAsync(new() { Timeout = 5_000 });
	}
}

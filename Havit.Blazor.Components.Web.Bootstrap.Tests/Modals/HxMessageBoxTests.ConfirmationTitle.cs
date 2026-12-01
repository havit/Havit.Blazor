using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Havit.Blazor.Components.Web.Bootstrap.Tests;

public partial class HxMessageBoxTests : BunitTestBase
{
	[Theory]
	[InlineData("en-US", "Confirmation")]
	[InlineData("cs-CZ", "Potvrzení")]
	[InlineData("de-DE", "Bestätigung")]
	[InlineData("it-IT", "Conferma")]
	[InlineData("uk-UA", "Підтвердження")]
	[InlineData("zh-CN", "确认")]
	public void HxMessageBoxService_ConfirmAsync_WithoutTitle_RendersLocalizedDefaultTitle(string cultureName, string expectedTitle)
	{
		// Arrange
		using var culture = CultureInfoExt.EnterScope(CultureInfo.GetCultureInfo(cultureName));
		var cut = Render<HxMessageBoxHost>();

		// Act
		ShowMessageBox(cut, messageBox => messageBox.ConfirmAsync("Do you really want to delete the item?"));

		// Assert
		cut.WaitForAssertion(() => Assert.Equal(expectedTitle, cut.Find(".modal-title").TextContent));
	}

	[Fact]
	public void HxMessageBoxService_ConfirmAsync_MarkupTextWithoutTitle_RendersDefaultTitle()
	{
		// Arrange
		using var culture = CultureInfoExt.EnterScope(CultureInfo.GetCultureInfo("en-US"));
		var cut = Render<HxMessageBoxHost>();

		// Act
		ShowMessageBox(cut, messageBox => messageBox.ConfirmAsync(new MarkupString("Do you <strong>really</strong> want to delete the item?")));

		// Assert
		cut.WaitForAssertion(() => Assert.Equal("Confirmation", cut.Find(".modal-title").TextContent));
		Assert.Equal("really", cut.Find(".modal-body strong").TextContent);
	}

	[Fact]
	public void HxMessageBoxService_ConfirmAsync_ExplicitTitle_RendersExplicitTitle()
	{
		// Arrange
		using var culture = CultureInfoExt.EnterScope(CultureInfo.GetCultureInfo("cs-CZ"));
		var cut = Render<HxMessageBoxHost>();

		// Act
		ShowMessageBox(cut, messageBox => messageBox.ConfirmAsync("Delete item", "Do you really want to delete the item?"));

		// Assert
		cut.WaitForAssertion(() => Assert.Equal("Delete item", cut.Find(".modal-title").TextContent));
	}

	[Fact]
	public void HxMessageBoxService_ConfirmAsync_ExplicitNullTitle_RendersNoTitle()
	{
		// Arrange
		var cut = Render<HxMessageBoxHost>();

		// Act
		ShowMessageBox(cut, messageBox => messageBox.ConfirmAsync(title: null, "Do you really want to delete the item?"));

		// Assert
		cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".modal-footer button")));
		Assert.Empty(cut.FindAll(".modal-title"));
	}

	[Fact]
	public void HxMessageBoxService_ShowAsync_RequestWithoutTitle_RendersNoTitle()
	{
		// Arrange
		var cut = Render<HxMessageBoxHost>();

		// Act
		ShowMessageBox(cut, messageBox => messageBox.ShowAsync(new MessageBoxRequest()
		{
			Text = "This is the text",
			Buttons = MessageBoxButtons.OkCancel
		}));

		// Assert
		cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".modal-footer button")));
		Assert.Empty(cut.FindAll(".modal-title"));
	}

	[Fact]
	public void HxMessageBoxService_ShowAsync_SettingsConfirmationTitle_OverridesLocalizedTitle()
	{
		// Arrange
		var cut = Render<HxMessageBoxHost>();

		// Act
		ShowMessageBox(cut, messageBox => messageBox.ShowAsync(new MessageBoxRequest()
		{
			UseDefaultConfirmationTitle = true,
			Text = "Do you really want to delete the item?",
			Buttons = MessageBoxButtons.OkCancel,
			Settings = new MessageBoxSettings() { ConfirmationTitle = "Title from settings" }
		}));

		// Assert
		cut.WaitForAssertion(() => Assert.Equal("Title from settings", cut.Find(".modal-title").TextContent));
	}

	[Fact]
	public void HxMessageBoxService_ShowAsync_EmptySettingsConfirmationTitle_RendersNoTitle()
	{
		// Arrange
		var cut = Render<HxMessageBoxHost>();

		// Act
		ShowMessageBox(cut, messageBox => messageBox.ShowAsync(new MessageBoxRequest()
		{
			UseDefaultConfirmationTitle = true,
			Text = "Do you really want to delete the item?",
			Buttons = MessageBoxButtons.OkCancel,
			Settings = new MessageBoxSettings() { ConfirmationTitle = String.Empty }
		}));

		// Assert
		cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".modal-footer button")));
		Assert.Empty(cut.FindAll(".modal-title"));
	}

	[Fact]
	public async Task HxMessageBox_UseDefaultConfirmationTitle_DefaultsConfirmationTitle_OverridesLocalizedTitle()
	{
		// Arrange
		var cut = Render<MessageBoxWithCustomDefaults>(parameters => parameters
			.Add(p => p.UseDefaultConfirmationTitle, true)
			.Add(p => p.Text, "Do you really want to delete the item?"));

		// Act
		await cut.InvokeAsync(() => cut.Instance.ShowAsync());

		// Assert
		Assert.Equal("Title from defaults", cut.Find(".modal-title").TextContent);
	}

	[Fact]
	public async Task HxMessageBox_UseDefaultConfirmationTitle_SettingsConfirmationTitle_OverridesDefaults()
	{
		// Arrange
		var cut = Render<MessageBoxWithCustomDefaults>(parameters => parameters
			.Add(p => p.UseDefaultConfirmationTitle, true)
			.Add(p => p.Settings, new MessageBoxSettings() { ConfirmationTitle = "Title from settings" })
			.Add(p => p.Text, "Do you really want to delete the item?"));

		// Act
		await cut.InvokeAsync(() => cut.Instance.ShowAsync());

		// Assert
		Assert.Equal("Title from settings", cut.Find(".modal-title").TextContent);
	}

	[Fact]
	public async Task HxMessageBox_UseDefaultConfirmationTitle_ExplicitTitle_RendersExplicitTitle()
	{
		// Arrange
		var cut = Render<MessageBoxWithCustomDefaults>(parameters => parameters
			.Add(p => p.UseDefaultConfirmationTitle, true)
			.Add(p => p.Title, "Explicit title")
			.Add(p => p.Text, "Do you really want to delete the item?"));

		// Act
		await cut.InvokeAsync(() => cut.Instance.ShowAsync());

		// Assert
		Assert.Equal("Explicit title", cut.Find(".modal-title").TextContent);
	}

	/// <summary>
	/// Raises the message box without awaiting the result (the task does not complete until the message box gets closed).
	/// </summary>
	private void ShowMessageBox(IRenderedComponent<HxMessageBoxHost> cut, Func<IHxMessageBoxService, Task> showAction)
	{
		var messageBoxService = Services.GetRequiredService<IHxMessageBoxService>();
		_ = cut.InvokeAsync(() => showAction(messageBoxService));
	}

	/// <summary>
	/// Message box with its own set of defaults (avoids modifying the static <see cref="HxMessageBox.Defaults"/> shared with other tests).
	/// </summary>
	private class MessageBoxWithCustomDefaults : HxMessageBox
	{
		protected override MessageBoxSettings GetDefaults() => Defaults with { ConfirmationTitle = "Title from defaults" };
	}
}

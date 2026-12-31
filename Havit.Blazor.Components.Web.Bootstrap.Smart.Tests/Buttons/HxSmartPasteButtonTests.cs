using System.Collections.ObjectModel;

namespace Havit.Blazor.Components.Web.Bootstrap.Smart.Tests;

public class HxSmartPasteButtonTests : BunitTestBase
{
	[Theory]
	[InlineData(ButtonIconPlacement.Start)]
	[InlineData(ButtonIconPlacement.End)]
	public void HxSmartPasteButton_IconOnly_DoesNotRenderSpacer(ButtonIconPlacement placement)
	{
		var cut = Render<HxSmartPasteButton>(parameters => parameters
			.Add(p => p.Icon, BootstrapIcon.Alarm)
			.Add(p => p.IconPlacement, placement));

		Assert.DoesNotContain('\u00A0', cut.Find("button").TextContent);
	}

	[Theory]
	[InlineData(ButtonIconPlacement.Start)]
	[InlineData(ButtonIconPlacement.End)]
	public void HxSmartPasteButton_Text_RendersSpacer(ButtonIconPlacement placement)
	{
		var cut = Render<HxSmartPasteButton>(parameters => parameters
			.Add(p => p.Icon, BootstrapIcon.Alarm)
			.Add(p => p.IconPlacement, placement)
			.Add(p => p.Text, "Paste"));

		Assert.Contains('\u00A0', cut.Find("button").TextContent);
	}

	[Theory]
	[InlineData(ButtonIconPlacement.Start)]
	[InlineData(ButtonIconPlacement.End)]
	public void HxSmartPasteButton_ChildContent_RendersSingleSpacer(
		ButtonIconPlacement placement)
	{
		var parameters = new Action<ComponentParameterCollectionBuilder<HxSmartPasteButton>>(builder => builder
			.Add(p => p.Icon, BootstrapIcon.Alarm)
			.Add(p => p.IconPlacement, placement)
			.AddChildContent("Paste"));
		var cut = Render(parameters);

		Assert.Equal(1, cut.Find("button").TextContent.Count(character => character == '\u00A0'));

		cut.Render(parameters);
		Assert.Equal(1, cut.Find("button").TextContent.Count(character => character == '\u00A0'));
	}

	[Fact]
	public void HxSmartPasteButton_CssClass_RendersOnButton()
	{
		var cut = Render<HxSmartPasteButton>(parameters => parameters
			.Add(p => p.Text, "Paste")
			.Add(p => p.CssClass, "my-button"));

		Assert.Contains("my-button", cut.Find("button").ClassList);
	}

	[Fact]
	public void HxSmartPasteButton_IconCssClass_RendersOnIcon()
	{
		var cut = Render<HxSmartPasteButton>(parameters => parameters
			.Add(p => p.Icon, BootstrapIcon.Alarm)
			.Add(p => p.IconCssClass, "my-icon"));

		Assert.Contains("my-icon", cut.Find("button .hx-icon").ClassList);
	}

	[Theory]
	[InlineData(null, false, ButtonIconPlacement.Start)]
	[InlineData(null, false, ButtonIconPlacement.End)]
	[InlineData(null, true, ButtonIconPlacement.Start)]
	[InlineData(null, true, ButtonIconPlacement.End)]
	[InlineData(true, false, ButtonIconPlacement.Start)]
	[InlineData(true, false, ButtonIconPlacement.End)]
	[InlineData(true, true, ButtonIconPlacement.Start)]
	[InlineData(true, true, ButtonIconPlacement.End)]
	[InlineData(false, false, ButtonIconPlacement.Start)]
	[InlineData(false, false, ButtonIconPlacement.End)]
	[InlineData(false, true, ButtonIconPlacement.Start)]
	[InlineData(false, true, ButtonIconPlacement.End)]
	public void HxSmartPasteButton_Spinner_RendersSpinnerUnlessDisabled(bool? spinner, bool hasIcon, ButtonIconPlacement placement)
	{
		var cut = Render<HxSmartPasteButton>(parameters => parameters
			.Add(p => p.Text, "Paste")
			.Add(p => p.Icon, hasIcon ? BootstrapIcon.Alarm : null)
			.Add(p => p.IconPlacement, placement)
			.Add(p => p.Spinner, spinner));

		bool spinnerExpected = spinner ?? true;
		Assert.Equal(spinnerExpected ? 1 : 0, cut.FindAll("button .smart-paste-icon-running").Count);
		Assert.Equal(hasIcon ? 1 : 0, cut.FindAll("button .hx-icon").Count);
		// The class hides the icon while the button is disabled, it must not be there without the spinner.
		Assert.Equal((hasIcon && spinnerExpected) ? 1 : 0, cut.FindAll("button .smart-paste-icon-normal").Count);
	}

	[Fact]
	public void HxSmartPasteButton_IconPlacementNull_UsesSettings()
	{
		var cut = Render<HxSmartPasteButton>(parameters => parameters
			.Add(p => p.Settings, new ButtonSettings { IconPlacement = ButtonIconPlacement.End })
			.Add(p => p.Text, "Paste")
			.Add(p => p.Icon, BootstrapIcon.Alarm)
			.Add(p => p.IconPlacement, null));

		Assert.StartsWith("Paste", cut.Find("button").InnerHtml.Trim());
	}

	[Fact]
	public void HxSmartPasteButton_ColorNull_UsesSettings()
	{
		var cut = Render<HxSmartPasteButton>(parameters => parameters
			.Add(p => p.Settings, new ButtonSettings { Color = ThemeColor.Danger })
			.Add(p => p.Color, null));

		Assert.Contains("btn-danger", cut.Find("button").ClassList);
	}

	[Fact]
	public void HxSmartPasteButton_SizeNull_UsesSettings()
	{
		var cut = Render<HxSmartPasteButton>(parameters => parameters
			.Add(p => p.Settings, new ButtonSettings { Size = ButtonSize.Large })
			.Add(p => p.Size, null));

		Assert.Contains("btn-lg", cut.Find("button").ClassList);
	}

	[Fact]
	public void HxSmartPasteButton_OutlineNull_UsesSettings()
	{
		var cut = Render<HxSmartPasteButton>(parameters => parameters
			.Add(p => p.Settings, new ButtonSettings { Color = ThemeColor.Danger, Outline = true })
			.Add(p => p.Outline, null));

		Assert.Contains("btn-outline-danger", cut.Find("button").ClassList);
	}

	[Fact]
	public void HxSmartPasteButton_AdditionalAttributes_AcceptsAnyReadOnlyDictionary()
	{
		var attributes = new ReadOnlyDictionary<string, object>(new Dictionary<string, object> { ["title"] = "Paste from clipboard" });
		var cut = Render(builder =>
		{
			builder.OpenComponent<HxSmartPasteButton>(0);
			builder.AddComponentParameter(1, nameof(HxSmartPasteButton.AdditionalAttributes), attributes);
			builder.CloseComponent();
		});

		Assert.Equal("Paste from clipboard", cut.Find("button").GetAttribute("title"));
	}
}

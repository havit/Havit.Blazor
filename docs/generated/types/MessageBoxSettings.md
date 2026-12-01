# MessageBoxSettings

Settings for the `HxMessageBox` and derived components.

## Properties

| Name | Type | Description |
|------|------|-------------|
| AbortButtonText | `string` | Text for the Abort button. |
| CancelButtonText | `string` | Text for the Cancel button. |
| ConfirmationTitle | `string` | Title of a confirmation message box raised without an explicit title (`HxMessageBox.UseDefaultConfirmationTitle`, e.g. `IHxMessageBoxService.ConfirmAsync(text)`). When not set, the localized `Confirmation` text is used. Set to an empty string to render no title. |
| IgnoreButtonText | `string` | Text for the Ignore button. |
| ModalSettings | `ModalSettings` | Settings for the underlying `HxModal` component. |
| NoButtonText | `string` | Text for the No button. |
| OkButtonText | `string` | Text for the OK button. |
| PrimaryButtonSettings | `ButtonSettings` | Settings for the primary dialog button. |
| RetryButtonText | `string` | Text for the Retry button. |
| SecondaryButtonSettings | `ButtonSettings` | Settings for the secondary dialog button(s). |
| YesButtonText | `string` | Text for the Yes button. |


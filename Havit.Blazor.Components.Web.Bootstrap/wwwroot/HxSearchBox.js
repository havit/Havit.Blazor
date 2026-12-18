export function initialize(inputId, hxSearchBoxDotnetObjectReference, keysToPreventDefault) {
	const inputElement = document.getElementById(inputId);
	if (!inputElement) {
		return;
	}

	inputElement.hxSearchBoxDotnetObjectReference = hxSearchBoxDotnetObjectReference;
	inputElement.hxSearchBoxKeysToPreventDefault = keysToPreventDefault;

	inputElement.addEventListener('keydown', handleKeyDown);

	inputElement.addEventListener('mousedown', handleMouseDown);
	inputElement.addEventListener('mouseup', handleMouseUp);
	inputElement.addEventListener('mouseleave', handleMouseLeave);
	inputElement.addEventListener('click', handleClick);

	const toggleElement = getToggleElement(inputElement);
	if (toggleElement) {
		toggleElement.hxSearchBoxInputElement = inputElement;
		// capture: runs before the HxDropdown hide handler registered on the same element
		toggleElement.addEventListener('hide.bs.dropdown', handleDropdownHide, { capture: true });
		toggleElement.addEventListener('shown.bs.dropdown', handleDropdownShown);
	}
}

function getToggleElement(inputElement) {
	return inputElement.closest('[data-bs-toggle="dropdown"]');
}

function handleKeyDown(event) {
	const key = event.key;

	// Only call Blazor for keys that need server-side handling (navigation keys)
	// Regular typing characters should be handled locally to prevent character dropping
	const keysToHandle = ["Enter", "NumpadEnter", "ArrowUp", "ArrowDown"];
	const needsBlazorHandling = keysToHandle.includes(key);
	
	if (needsBlazorHandling) {
		event.target.hxSearchBoxDotnetObjectReference.invokeMethodAsync("HxSearchBox_HandleInputKeyDown", key);
	}

	if (event.target.hxSearchBoxKeysToPreventDefault.includes(key)) {
		event.preventDefault();
	}
}

function handleMouseDown(event) {
	event.target.hxSearchBoxDotnetObjectReference.invokeMethodAsync("HxSearchBox_HandleInputMouseDown");
	event.target.clickIsComing = true;

	// The input is inside the dropdown toggle, so a click toggles the dropdown. When the input already has focus
	// and the dropdown is shown (e.g. opened on focus from the keyboard), the click would close it (#1960).
	// Only the primary button produces a click that consumes the flag.
	const toggleElement = getToggleElement(event.target);
	event.target.clickWouldHideDropdown = (event.button === 0)
		&& (document.activeElement === event.target)
		&& !!toggleElement
		&& toggleElement.classList.contains('show');
}

function handleClick(event) {
	// The dropdown toggles in the same click dispatch (document-level Bootstrap handler), so clear the flag afterwards.
	const inputElement = event.target;
	setTimeout(() => inputElement.clickWouldHideDropdown = false);
}

function handleDropdownHide(event) {
	const inputElement = event.currentTarget.hxSearchBoxInputElement;
	if (inputElement && inputElement.clickWouldHideDropdown) {
		inputElement.clickWouldHideDropdown = false;
		event.preventDefault();
		event.stopImmediatePropagation();
	}
}

function handleDropdownShown(event) {
	// The click opened the dropdown instead of closing it, nothing to cancel.
	const inputElement = event.currentTarget.hxSearchBoxInputElement;
	if (inputElement) {
		inputElement.clickWouldHideDropdown = false;
	}
}
function handleMouseUp(event) {
	event.target.hxSearchBoxDotnetObjectReference.invokeMethodAsync("HxSearchBox_HandleInputMouseUp");
	event.target.clickIsComing = false;
}

function handleMouseLeave(event) {
	// fixes #702 where the dropdown is not shown after selecting input content with mouse
	// (the input does not receive mouseup when the mouse is released outside of the input)
	event.target.hxSearchBoxDotnetObjectReference.invokeMethodAsync("HxSearchBox_HandleInputMouseLeave");
	event.target.clickIsComing = false;
	event.target.clickWouldHideDropdown = false;
}

export function scrollToFocusedItem() {
	const focusedElements = document.getElementsByClassName("hx-dropdown-item-focused");
	if (focusedElements && focusedElements[0]) {
		focusedElements[0].scrollIntoView({ behavior: 'instant', block: 'nearest', inline: 'start' });
	}
}

export function dispose(inputId) {
	const inputElement = document.getElementById(inputId);
	if (!inputElement) {
		return;
	}

	inputElement.removeEventListener('keydown', handleKeyDown);
	inputElement.removeEventListener('mousedown', handleMouseDown);
	inputElement.removeEventListener('mouseup', handleMouseUp);
	inputElement.removeEventListener('mouseleave', handleMouseLeave);
	inputElement.removeEventListener('click', handleClick);

	const toggleElement = getToggleElement(inputElement);
	if (toggleElement) {
		toggleElement.removeEventListener('hide.bs.dropdown', handleDropdownHide, { capture: true });
		toggleElement.removeEventListener('shown.bs.dropdown', handleDropdownShown);
		toggleElement.hxSearchBoxInputElement = null;
	}
	inputElement.hxSearchBoxDotnetObjectReference = null;
	inputElement.hxSearchBoxKeysToPreventDefault = null;
}

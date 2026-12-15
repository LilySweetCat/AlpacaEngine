# Code rules

Follow KISS, DRY and YAGNI. Write simple, readable code that is easy to modify later.

## Formatting and naming

- Add blank lines around `if` statements, methods, functions, and `for` and `foreach` blocks.
- Separate logical groups of variable declarations with blank lines. Keep related declarations together.
- Group fields by access modifier and separate those groups with blank lines. Within each group, place non-`readonly` fields first and add a blank line before the `readonly` fields.
- Use blank lines and separate methods to organize logical blocks.
- Name variables and methods according to their purpose.
- Explain magic numbers with a comment. Write code comments in English.

## Editor appearance

- Keep editor colors, opacity, rounding and spacing in [EditorTheme.cs](src/Editor/EditorTheme.cs).
- Reuse current ImGui style colors and sizes when appropriate.
- For custom elements such as viewport overlays, add clearly named values to `EditorTheme` and use them when drawing.

## Editor windows

- When adding a new editor window, add a checkable item for it in the top-level `Editor` menu so users can hide and reopen it.
- Use the same visibility flag for the menu item and the window's close button.

<!-- cratis-ai-managed: skills/cratis-screenplay-model-interaction/references/navigation-reachability.md -->
# Navigation reachability

The opt-in `navigation` completeness check (`screenplay <folder> --check navigation`) warns `PLAY0537` for every screen that no path from an entry point reaches. Like every completeness check, it runs only when the whole application has no source errors, and it proves structure, not runtime behavior.

## Entry points

Navigation declared outside every screen is an entry point for the screen it leads to:

- `contribute to <Outlet>` with `navigate to <Screen>`;
- a navigation `item` whose `target <Module>.<Feature> screen <Screen>` selects a screen (Stage does not yet honor the `screen` part, so this clears the warning without a working route there);
- `navigate to` or `open dialog` in an interaction outside a screen, for example on a layout or module, including a named behavior attached there with `uses`. `open dialog` leads to every screen that fills that dialog template.

These are not entry points: a named `behavior` that no `uses` attaches, a screen or dialog template that no screen uses, and a `form` on its own. Deep links, routes typed by hand and opaque code are not inferred, so a screen reached only that way is still reported.

## Edges between screens

From a reached screen, the check follows its `navigate to` (including `on row-click navigate to`) and `open dialog` actions, its interactions and attached behaviors, and the `on submit` navigation of a `form` for a command the screen issues. A template's behaviors count as edges from each screen that uses the template.

## Read the findings

- With no entry points at all, one application-level finding says that none of the screens is reachable.
- Otherwise each unreachable screen is reported where it is declared.
- Screens that link only to each other form a closed group: those links never create an entry point, so every screen in the group is reported.

Fix a finding by modeling how a user really arrives: add a `contribute to` a navigation outlet with `navigate to` one screen of the group, and keep the existing links. Do not remove a screen or its links only to silence the warning.

<!-- cratis-ai-managed: skills/cratis-components-theme-application/references/renderer-adapters.md -->
# Select a renderer by its installed manifest

Keep Core unless a required presentation belongs to a renderer. Compare the installed adapter's declared slots and peer dependencies with the host. Do not infer coverage from a vendor name or a fixed count. For example, MUI and Designsystemet can supply `dialogs.dialog`; selecting a dialog renderer does not replace the consumer-facing command dialog API.

Pass the selected manifest as `library` on the existing `CratisComponentsProvider`; for MUI, import `muiUiLibrary` from `@cratis/components.mui` and set `library={muiUiLibrary}`. Follow the adapter's required setup. Leave slots outside its declared coverage on the built-in implementation unless stricter coverage is required.

Keep configuration decisions separate: `libraryMode` defines the required renderer coverage, `rendererFallback` governs an unresolved slot, and `overlayEnvironment` sets where overlays live. Keep secrets out of renderer setup. Test an actual dialog, including focus return, rather than treating successful provider construction as evidence that the intended renderer was used.

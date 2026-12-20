<!-- cratis-ai-managed: skills/cratis-components-theme-application/references/renderer-adapters.md -->
# Select a renderer by its installed manifest

Keep the built-in renderer unless a required presentation belongs to a vendor. Before selecting an adapter, compare the slots it declares and its peer dependencies with the host. Never infer coverage from the vendor's name. Every adapter implements the nine presentation slots of the `stable-presentation/v1` profile: `common.button`, `common.iconButton`, `common.textInput`, `common.textArea`, `common.checkbox`, `common.radio`, `common.switch`, `common.progress` and `common.surface`. An adapter's atomic slots are optional and differ per adapter.

| Package | Manifest | Atomic slots | Vendor setup the application owns |
| --- | --- | --- | --- |
| `@cratis/components.mui` | `muiUiLibrary` | `common.tooltip`, `common.numberInput`, `dialogs.dialog`, `datatables.paginator` | MUI and Emotion peers. The manifest mounts an MUI `ThemeProvider`. Put application theming in an outer MUI `ThemeProvider`; the adapter reuses it or converts it to a CSS-variable theme. For server rendering, mount a per-request Emotion `CacheProvider` outside the Components provider. |
| `@cratis/components.primereact` | `primeReactUiLibrary` | `datatables.paginator`, `dialogs.dialog` | PrimeReact, `@primereact/core`, `@primereact/ui` and `@primeuix/themes` peers. Requires an outer `PrimeReactProvider` that holds the license key and theme, plus `rendererSetup` `cratis-primereact.license-configured: true`. Otherwise it fails with `CRATIS-UI-1005`. |
| `@cratis/components.primereact10` | `primeReact10UiLibrary` | `datatables.paginator` | `primereact` peer and one PrimeReact theme stylesheet imported once. An outer `PrimeReactProvider` is optional. |
| `@cratis/components.designsystemet` | `designsystemetUiLibrary` | `dialogs.dialog`, `common.numberInput`, `common.tooltip`, `datatables.paginator` | `@digdir/designsystemet-react` and `@digdir/designsystemet-css` peers. Import the Designsystemet CSS and a theme before the Cratis stylesheets, and load the `themes/designsystemet` bridge so Cratis-owned surfaces follow the same theme; the adapter bundles no CSS. |

No adapter implements `dropdown.select` or `display.datePicker`. Under the default `rendererFallback` they use the built-in implementation; under `throw`, rendering a select or date picker fails with `CRATIS-UI-1003`. Install each adapter at exactly the same version as `@cratis/components`. React and ReactDOM are peers of every adapter. Run the build and server on a Node runtime that satisfies the adapter package's declared `engines.node`. Selecting a dialog slot changes the dialog's presentation only; the `CommandDialog` API stays the same.

Pass the manifest as `library` on the existing `CratisComponentsProvider`. These settings are independent of each other:

- `libraryMode` decides how manifest diagnostics surface: `strict` throws, `degrade` logs after mount. It does not cover errors the adapter's own provider throws at render: a missing PrimeReact license setup fails with `CRATIS-UI-1005` in either mode.
- `rendererFallback` governs an undeclared slot: `core` uses the built-in implementation, `throw` rejects it.
- `overlayEnvironment` chooses the portal container.

Adapter-rendered visuals follow the vendor theme, not the `--cratis-*` color tokens. Overlays an adapter renders for Components stay Cratis-managed: the MUI and Designsystemet tooltips mount in the Cratis overlay container (`overlayEnvironment`, or the container of the dialog they open in) and stack by `--cratis-z-index-tooltip`; adapter dialog shells stack by `--cratis-z-index-dialog` and give descendant overlays a container inside the dialog. Vendor components you render directly, outside Components, keep the vendor's own portal and z-index configuration. When those and Components overlays can open at once, choose containers that local overflow does not clip and set an explicit layer order. Keep the theme CSS available in every container.

Renderer diagnostics:

| Code | Meaning |
| --- | --- |
| `CRATIS-UI-1001` | ABI mismatch |
| `CRATIS-UI-1002` | Missing requirement |
| `CRATIS-UI-1003` | Strict profile fallback |
| `CRATIS-UI-1004` | Missing upstream peer |
| `CRATIS-UI-1005` | Missing license key/provider attestation |
| `CRATIS-UI-1006` | Nested provider selected a conflicting library |
| `CRATIS-UI-1007` | Server-rendering contract violation |
| `CRATIS-UI-1008` | Duplicate resolution |
| `CRATIS-UI-1009` | Deprecated slot |

Successful provider construction does not show that the intended renderer was used. Open an actual dialog and check focus return. If the workflow needs a vendor grid or editing model, render the vendor components yourself and connect them to the generated Arc contracts; adapters do not route Components tables to vendor grids.

Write your own adapter only when no published adapter covers the design system. It must implement all nine presentation slots, may add atomic slots, and ships static package metadata and a passing conformance run. It changes how primitives look, never the forms, tables, dialog result flow or pages. Your language reference links the authoring contract.

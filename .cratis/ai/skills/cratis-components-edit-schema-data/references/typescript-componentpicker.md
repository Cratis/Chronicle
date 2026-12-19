<!-- cratis-ai-managed: skills/cratis-components-edit-schema-data/references/typescript-componentpicker.md -->
# ComponentPicker in TypeScript

Import from `@cratis/components/ComponentPicker`. Render pickers under `CratisComponentsProvider`.

- `useComponentPicker({ resolve? })` → `{ isPicking, start: () => Promise<PickedComponent | null>, cancel, picker }`; render `picker` once.
- `ComponentPicker`: `active: boolean`, `onPick: (picked: PickedComponent) => void`, `onCancel: () => void`, `resolve?`.
- `ComponentResolver`: `(element: Element) => Record<string, unknown> | undefined`; the result becomes `picked.context`.
- `PickedComponent`: `component`, `id?`, `part?`, `element`, `rect` (`x`, `y`, `width`, `height`, `top`, `right`, `bottom`, `left`), `presentationProperties`, `ancestors`, `context`.
- `describeComponentElement(root: Element, target?: Element | null, resolve?)` → `PickedComponent`.
- `ComponentHighlight`: `target: Element | PickedComponent | null`, `label?`.
- `PresentationPropertyEditor`: `picked`, `onChange: (changes: PresentationChange[]) => void`, `preview?: boolean`, `className?`.
- `PresentationChange`: `{ property, from, to }`.
- `proposedChanges(picked, draft: Record<string, PresentationPropertyValue>)` → `PresentationChange[]`.
- `previewPresentationChanges(element, changes)` → `() => void` (revert; calling it twice is harmless).
- `describeComponent<TProps>(name, properties: PresentationPropertyDescriptor<TProps>[])` → `ComponentDescriptor<TProps>`; declare it once at module level.
- `PresentationPropertyDescriptor<TProps>`: `name` (a key of `TProps`), `label`, `description?`, `defaultValue?`, and `type: 'string' | 'boolean' | 'number'`, or `type: 'enum'` with `values`.
- `useComponentPresentation(descriptor, props, id?)` → `[effectiveProps, marker]`; render from `effectiveProps` and spread `marker` on the root element.
- `componentMarker(name, id?)` → `{ 'data-cratis-component', 'data-cratis-component-id'? }`, for a pickable component without editable properties.
- `knownComponentDescriptors()`, `registeredComponentFor(element)`; attribute names `componentAttribute`, `componentIdAttribute`, `componentInstanceAttribute`.
- `data-cratis-picker-ignore` on a host element: hover and clicks inside it are neither highlighted nor picked and reach the element normally (for example a Stop picking button that calls `cancel`).

For examples, see Pick a component and Make a component pickable in the composition reference.

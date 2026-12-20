<!-- cratis-ai-managed: skills/cratis-components-edit-schema-data/references/typescript-objectnavigationalbar.md -->
# ObjectNavigationalBar in TypeScript

Import `ObjectNavigationalBar` from `@cratis/components/ObjectNavigationalBar`.

- `navigationPath: string[]` — the segments below the root; you own it.
- `onNavigate: (index: number) => void` — keep `navigationPath.slice(0, index)`.
- `backLabel?: string`; `className?: string`.

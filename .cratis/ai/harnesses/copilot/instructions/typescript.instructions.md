---
applyTo: "**/*.ts, **/*.tsx"
paths:
  - "**/*.ts"
  - "**/*.tsx"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/typescript.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# TypeScript

- Never edit generated proxies, `node_modules` or build caches to clear an error, because the next generate or install overwrites them. Fix the source boundary and regenerate. See `cratis-arc-generate-proxies`.
- Never give a `.tsx` the same basename as a `.ts` in its folder: import resolution picks the `.ts`, often a generated proxy, and silently drops the component. Name the component for what it renders; when generated proxies must keep the plain name, turn on the proxy file suffix (`cratis-arc-generate-proxies`).
- Use `unknown` with explicit narrowing instead of `any` or double assertions, so the compiler keeps checking. Keep domain values typed until formatting them for display.
- Outside a backend slice file (see `vertical-slices`), give each named type and enum its own file named after it, exported through the folder's `index.ts` where the package uses barrels; keep a component's props beside the component. Never collect types in a grab-bag `types.ts` or `models.ts`.
- Model a set of named domain values you own as an `enum`, never a string-literal union, so a rename and an exhaustive `switch` are compiler-checked. Import and export enums as values, never with `type`. Leave an external string contract as the strings it is, and use no enums in scripts limited to erasable syntax.
- Keep a generated `bigint` as `bigint`; converting it with `Number()` loses precision.

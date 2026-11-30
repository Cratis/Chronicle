---
applyTo: "**/*.ts,**/*.tsx"
paths:
  - "**/*.ts"
  - "**/*.tsx"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/typescript.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# TypeScript conventions

- Group files by feature. Give named types and enums their own files and export the public surface through `index.ts` where the package uses barrels. Keep component props beside their component. Avoid grab-bag files and redundant folder-name prefixes.
- Use enums for owned sets of named domain values, not for external string contracts or scripts restricted to erasable TypeScript. Import and export enums as values.
- Prefer `const`, descriptive names and American English. Follow the application's localization convention; Cratis does not require one.
- Use `unknown` and narrow it, or use a real generic constraint. Do not hide a type mismatch with `any` or a double assertion. Keep React events distinct from DOM events. Preserve precision when a generated type uses `bigint`.
- Don't give `.ts` and `.tsx` files in the same folder the same basename: TypeScript may exclude the `.tsx` file. Name the component for what it renders. If generated Arc proxies need distinct names, set the generator's `CratisProxiesUseProxyFileSuffix` MSBuild property to `true`.
- Use the repository's type-check and lint commands. Never edit generated proxies, `node_modules/` or build caches; change the source or fix the owning package. For proxy generation and binding, use **cratis-arc-generate-proxies** and **cratis-arc-react-bind-slice**.

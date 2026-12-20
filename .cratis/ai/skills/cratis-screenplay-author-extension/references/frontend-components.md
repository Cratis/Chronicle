<!-- cratis-ai-managed: skills/cratis-screenplay-author-extension/references/frontend-components.md -->
# Frontend components

Read this when you implement a `react` or `mount` component. The API comes from the npm package `@cratis/scene.extensions` and always runs as JavaScript or TypeScript in the browser, whatever the backend language.

- Export each component from the `frontend` entry under its contract name.
- `reactComponent(Component)`: a `react` component, web only.
- `mountComponent(factory, platforms)`: a framework-neutral `mount` component. The factory gets the host element, the properties and the context, and returns `update(properties)` and `unmount()`. Platforms default to web.
- Context: `user`, `tenant`, `locale`, `theme`, `settings` (public only), `strings`, `invoke(ability, inputs)`, `raise(signal, values)`, `on(trigger, handler)`, `subscribe`, `renderSlot(host, slot)`. `invoke` reaches only abilities the contract lists under `invokes`; `raise` only signals it declares under `raises`.
- React hooks: `useInvoke`, `useRaise`, `useTrigger`, `useUser`, `useTenant`, `useLocale`, `useTheme`, `useSettings`, `useStrings` and `useExtensionContext`.
- Composition: `MountedComponent`, `ExtensionSlot`, `ExtensionContextProvider` and `mountExtensionComponent`.
- Testing: `createExtensionContext(init)` and `createExtensionConformanceChecks(subject)`. Run the conformance kit in the package's specs. `validateFrontendManifest`, `findExtensionComponent` and `supportsPlatform` check manifests.
- `cratis extension verify --run-frontend` loads the built entry under Node.js and compares its exports with the contract: every react or mount component exported under its name with the declared kind and platforms, and no undeclared export. Without Node.js the check is skipped, which fails under `--strict`.

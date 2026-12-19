<!-- cratis-ai-managed: skills/cratis-arc-react-bind-slice/references/typescript-host.md -->
# Arc React host setup

## Contents

- Packages and compiler settings
- Entry point
- Provider order
- Development proxy
- Build and lint
- Startup globals
- Read next



Names such as `App`, `fleet` and the header values are illustrative; use the application's own.

## Packages and compiler settings

Install `@cratis/arc`, `@cratis/arc.react`, `@cratis/fundamentals`, `reflect-metadata`, `react` and `react-dom`. Keep `@cratis/arc` and `@cratis/arc.react` on the same release so one runtime is shared. Declare every package a screen imports directly, such as an icon package, in the application's own dependencies.

Generated proxies and models use decorators. In `tsconfig.json`:

```json
{
    "compilerOptions": {
        "experimentalDecorators": true,
        "emitDecoratorMetadata": true
    }
}
```

In an application created from the Cratis template these options live in `.frontend/tsconfig.json`, which includes every `.ts` and `.tsx` file of the project, and the root `tsconfig.json` only extends it. Keep that file's `useDefineForClassFields: false`, bundler module resolution and `noEmit`.

Vite's default transform does not emit decorator metadata. Add `@cratis/arc.vite` as a development dependency when classes rely on constructor injection or typed parameters (view models):

```ts
import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import { EmitMetadataPlugin } from '@cratis/arc.vite';

export default defineConfig({
    plugins: [react(), EmitMetadataPlugin()]
});
```

- The plugin processes `.ts` files; keep decorated classes out of `.tsx`, or pass `EmitMetadataPlugin({ fileRegEx: /\.tsx?$/ })`.
- It reads the compiler options from `tsconfig.json` in the folder the dev server or build is started from, and does not follow `extends`. When the options live in another file, pass `EmitMetadataPlugin({ tsconfigPath })` with that file's path.
- **Edge case:** `AddQueryStringToReferences('v=42')`, also from `@cratis/arc.vite`, appends that query string to the module paths of `import ... from` and `export ... from` statements in the built chunks, and to root-relative `url(/...)` references in the built CSS. It rewrites nothing else, such as dynamic imports or relative CSS URLs. Use it only for a host that cannot serve content-hashed file names.

## Entry point

The metadata polyfill is the first import, before any module that declares decorated classes.

```tsx
import 'reflect-metadata';
import { createRoot } from 'react-dom/client';
import { Arc } from '@cratis/arc.react';
import { App } from './App';

createRoot(document.getElementById('root')!).render(
    <Arc>
        <App />
    </Arc>
);
```

## Provider order

`<Arc>` is outermost. Add only the providers the application uses, in this order:

```tsx
<Arc>
    <CratisComponentsProvider toaster>   {/* @cratis/components */}
        <DialogComponents confirmation={ConfirmationDialog} busyIndicator={BusyIndicatorDialog}>
            <MVVM>                       {/* @cratis/arc.react.mvvm */}
                <BrowserRouter>          {/* react-router-dom */}
                    <Routes>
                        <Route path="/vehicles" element={<Vehicles />} />
                    </Routes>
                </BrowserRouter>
            </MVVM>
        </DialogComponents>
    </CratisComponentsProvider>
</Arc>
```

- **Where it lives.** The entry module renders `<Arc>` and the Components provider around `<App />`; `App.tsx` renders the rest, with one route per feature composition page (see [Routes, layout and menu](typescript-navigation.md)).
- **`DialogComponents`** (`@cratis/arc.react/dialogs`) supplies the confirmation and busy-indicator dialogs that `useConfirmationDialog()` and `useBusyIndicator()` open; `ConfirmationDialog` and `BusyIndicatorDialog` come from `@cratis/components/Dialogs`. Without it a confirmation resolves as cancelled at once and nothing is shown. See `cratis-components-coordinate-feedback` (where installed).
- **Components provider and the router.** The provider sits directly inside `<Arc>` and outside the router, as shown. The one exception: when you pass it `value.router` so that Components links navigate client-side, render it inside the router, because that value is built from router hooks. See `cratis-components-theme-application` (where installed).
- For a multilingual application, `ArcComponentsProvider` takes the place of `CratisComponentsProvider`; see [UI language](typescript-localization.md).

## Development proxy

The browser talks to the Vite dev server, so every backend path it calls needs a proxy entry. Arc needs two: `/.cratis` (identity and the live-query hub) and `/api` (generated command and query routes).

```ts
export default defineConfig({
    server: {
        proxy: {
            '/.cratis': { target: 'http://localhost:5000', ws: true },
            '/api': { target: 'http://localhost:5000', ws: true }
        }
    }
});
```

- The target is the backend's own address; change it when the backend port changes.
- `ws: true` forwards WebSocket upgrades. Set it on every path that can carry a live query.
- Proxying only `/api` breaks the identity request and every live query through the hub.
- Add an entry for every other backend path the browser calls, such as an API description page.

## Build and lint

- **Build.** The template's `build` script type-checks the whole frontend before it bundles. It is the check that catches a renamed or removed backend property after proxies are regenerated: run it after every backend contract change. The bundle goes to the folder the backend serves as static files; that folder is build output, never edited by hand.
- **Lint.** One flat configuration at the project root:

```js
import cratis from '@cratis/eslint-config';
import arc from '@cratis/eslint-plugin-arc';
import components from '@cratis/eslint-plugin-components';

export default [
    { ignores: ['.cratis/**'] },
    ...cratis.configs.consumer,
    ...arc.configs.recommended,
    ...components.configs.recommended,
];
```

The Arc configuration skips generated proxies, recognizing them by their content, so proxies beside hand-written files need no path list. Never add a suppression to a generated file. For what the rules check, see `cratis-code-review` (where installed).

## Startup globals

Set these on `Globals` before the first render, next to the polyfill import:

```ts
import { Globals } from '@cratis/arc';
import { QueryHttpMethod, lengthBasedQueryHttpMethod } from '@cratis/arc/queries';

Globals.queryPollingOptions = { ...Globals.queryPollingOptions, intervalMs: 10_000 };
Globals.queryHttpMethod = QueryHttpMethod.Query;
// or, to keep short queries on GET and switch only long URLs:
Globals.queryHttpMethodResolver = lengthBasedQueryHttpMethod({ threshold: 1500 });
```

- **Polling timing** (`queryPollingOptions`), with defaults: `intervalMs` 5000, `minIntervalMs` 1000, `maxIntervalMs` 60000, `backoffMultiplier` 2, `jitterRatio` 0.2. An observable query instance used outside the hooks overrides them with `setPollingOptions({ intervalMs })` before it subscribes.
- **Snapshot-query HTTP method**: a method the generator emitted on the proxy wins, then `queryHttpMethodResolver`, then `queryHttpMethod` (`Get` unless set). `Query` sends arguments, paging and sorting in the request body and never falls back; an argument bound to a route parameter is still part of the URL path, so keep sensitive values out of the route. `Auto` tries QUERY and retries as GET when the server refuses the method or the request fails with a network or CORS error, and then stays on GET for that backend, so use it only when arguments are safe in a URL. `lengthBasedQueryHttpMethod` switches above a URL length (2000 characters unless `threshold` is given) to `whenLong` (`Auto` unless given). `resetQueryHttpMethodResolution()` forgets what `Auto` learned, after a network change or between tests.

## Read next

- [`typescript-host-requests.md`](typescript-host-requests.md) — read when configuring request URLs, headers or credentials per transport, or the observable query transport.
- [`typescript-host-context.md`](typescript-host-context.md) — read when sharing slice and application context across features.

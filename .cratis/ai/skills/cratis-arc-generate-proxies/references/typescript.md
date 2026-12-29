<!-- cratis-ai-managed: skills/cratis-arc-generate-proxies/references/typescript.md -->
# Generate clients from a Node backend

## Contents

- Generate before compiling the client
- Align routes and output
- Inspect the published contract
- Integrate with custom tooling
- Not supported in this SDK

Use source mode for decorated commands and queries. It reads the backend TypeScript program, not a running server. Names below are illustrative.

## Generate before compiling the client

Install `npm install -D @cratis/arc.proxygenerator` in the backend. In a React frontend install `@cratis/arc`, `@cratis/arc.react`, `@cratis/fundamentals`, `reflect-metadata`, `react` and `react-dom`. Keep the backend `@cratis/arc.core` dependency out of browser code: import the generated proxy, not the command handler.

From the backend package root, put this invocation in the generation step of the build, after installing dependencies and before type-checking the frontend:

```sh
mkdir -p Web/src/generated
npx arc-proxygenerator --project "$PWD/tsconfig.json" --artifacts "$PWD/Features" \
  --output "$PWD/Web/src/generated" --metadata "$PWD/Features/generatedMetadata.ts"
```

Supply absolute paths. `--project` must resolve the backend imports; `--artifacts` is the directory of source declarations the host discovers; `--output` must already exist. `--metadata` also publishes inferred server bindings. In startup code import `{ metadata }` from the generated module and call `builder.useGeneratedMetadata(metadata)` **before** `discover()` or `add()`. A startup shape check does not catch every source change. For CI, append `--check-metadata` to the same command: it compares just that module without writing anything and cannot watch. For a client-only build where the server already uses inferred bindings, replace `--metadata <file>` with `--use-generated-metadata`. With neither flag the analyzer does not assume inferred server bindings.

## Align routes and output

Append options only for the corresponding host or consumer choice:

| Example | Effect |
| --- | --- |
| `--root-namespace Workplace` | Prefix namespaces derived from folders under the artifact root (default: no prefix); match discovery `rootNamespace`. |
| `--api-prefix internal` | Match `generatedApis.routePrefix` (normally `api`). |
| `--segments-to-skip 1` | Drop leading namespace segments for **both** route and filename; match `generatedApis.segmentsToSkipForRoute`. Default: zero. |
| `--skip-command-name-in-route` | Match `generatedApis.includeCommandNameInRoute: false`; otherwise include the command name by convention. |
| `--skip-query-name-in-route` | Match `generatedApis.includeQueryNameInRoute: false`; otherwise include the query name by convention. |
| `--output "$PWD/Features" --use-proxy-file-suffix` | Replace the separate output setting to co-locate. `.proxy.ts` is required for overlapping artifact output; barrels are suppressed automatically there. The suffix also works in separate output. |
| `--skip-index-generation` | Omit folder `index.ts` exports in separate output. |
| `--skip-output-deletion` | Keep stale owned files. Normally only changed owned files are replaced, stale ones removed, and handwritten collisions rejected. |
| `--js-import-specifiers` | Include `.js` on local imports for native ESM instead of extensionless bundler imports. |
| `--type-mapping 'Workplace.Rooms.RoomId=@example/rooms#RoomKey'` | Use the package's named export rather than generating the model. Key = root namespace + folders + type. Without `#RoomKey` the export is `RoomId`. Repeat for distinct types; install the mapped package in the consumer. |
| `--emit-interfaces` | Emit model shapes rather than classes. Use only when class-based hydration is unnecessary. |
| `--scalar-concept-subclasses` | Type indirect or generic concept subclasses by their underlying scalar; deprecated empty class exports remain. |
| `--skip-react-hooks` | Emit imperative proxies without React imports or static hook/`when` helpers. |
| `--watch` | Generate once, then regenerate on source changes. With `--watch-poll-interval 2000`, wait at least two seconds between fallback scans; zero disables polling, not filesystem notifications. Defaults: 1000 ms on macOS, 5000 elsewhere. |

To request HTTP QUERY on a particular query, use `@query({ httpMethod: QueryHttpMethod.Query })` with `QueryHttpMethod` from `@cratis/arc.core`. `Get` and `Auto` are alternatives. This changes the proxy, not the host: don't require QUERY with `generatedApis.enableQueryHttpMethod: false`. Decorator preferences must be statically resolvable; `treatWarningsAsErrors: true` on `@command` or `@query` also travels to the proxy.

## Inspect the published contract

For `ReserveRoom.use()` expect `[command, setValues, clearValues]`; inspect payload fields and typed response on the generated command. Only representable validation rules project to the client; keep authoritative checks on the server (`cratis-arc-validate-command`; Node: `cratis-arc-validation-typescript`). Query arguments describe request parameters, not injected services. Snapshot `.use()` returns result, perform and sorting setter; observable single-result `.use()` returns only the result, observable collection `.use()` also returns a sorting setter. `.useSuspense()` and `.when` provide suspense and conditional forms. Collections add `sortBy`, `.useWithPaging(pageSize, …)` and `.useSuspenseWithPaging(pageSize, …)` with page and page-size setters; observable collections also have `.useChangeStream(…)`. Prefer scalar sort fields. Generating these helpers does not configure server-side paging.

## Integrate with custom tooling

Use the exported ESM functions from `@cratis/arc.proxygenerator` if a CLI invocation does not fit the build. Here `project`, `artifacts`, `metadataPath` and `output` are absolute paths as above:

```ts
import { analyzeSource, generateFromSource, renderGeneratedMetadata, renderSource } from '@cratis/arc.proxygenerator';

const analysis = analyzeSource(project, artifacts);
const modules = renderSource(analysis, { onDiagnostic: console.warn }); // filename → source; no writes
const serverModule = renderGeneratedMetadata(project, artifacts, metadataPath); // text only
const changed = await generateFromSource({ project, artifacts, output, metadata: metadataPath });
```

`renderSource(analysis, { recordedRules })` uses the supplied map of operation identity to recorded rules in preference to extracted rules for matching keys. The key joins namespace and owner, plus method name for queries. Use `generateFromSource` for normal publication with collision and ownership checks.

For low-level `defineCommand` / `defineQuery` registrations, describe outputs with `clientOutput`, then serialize `exportClientManifest(server)` from `@cratis/arc.core`. Run `npx arc-proxygenerator "$PWD/client-manifest.json" "$PWD/Web/src/generated"` (existing real directory; JSON input at most 4 MiB). In ESM tooling, `renderClientManifest(manifest)` validates and renders to a filename/content map; `await generateClient(manifest, output)` validates and writes. This explicit contract is not a substitute for analyzing decorated source.

## Not supported in this SDK

- No generation-disable, disabled-notice or incremental-cache switch: omit the build step when no client is needed; regenerate to refresh.
- No endpoint-group selector, namespace-root folder map, independent layout trim, source-file bundling, or custom header: select the correct artifacts and output roots; use generated imports as written.
- No package-wide mapping, type/namespace exclusion filters or extra model roots: map shared types individually and publish other shared contracts in a separate package.
- No response-override option or target-client compatibility profile: give the backend a statically resolvable return type and type-check against the installed client packages.
- No client validation mode: there is no switch that stops the generator emitting client validators so that only the server evaluates the rules (the C# build has one, `CratisProxiesClientValidation`). Server validation stays authoritative either way.
- No full proxy check or validation projection report: regenerate in a clean checkout and check generated changes (including new files); inspect diagnostics and generated validators. Metadata check alone does not verify clients.
- No availability manifest, adapter generator, endpoint-options resource, generated slice-location API, or OpenAPI/Screenplay companion output: register artifacts on the host, match routing explicitly and obtain any separate tooling contract from its owner.

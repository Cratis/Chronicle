<!-- cratis-ai-managed: skills/cratis-arc-generate-proxies/references/csharp.md -->
# Generate TypeScript clients from a C# project

## Contents

- Generate and verify
- Match the running endpoints
- Choose outputs only when needed
- What the build owns in the output tree
- Map namespaces and types
- Compare output or inspect validation without publishing
- Not supported in this SDK
- Common mistakes

Build the project that owns the Arc endpoints. `Cratis` brings in `Cratis.Arc.ProxyGenerator.Build`; when using `Cratis.Arc` alone, reference the build package explicitly. Use the matching `@cratis/arc` client in the frontend. Names below are illustrative.

## Generate and verify

For an existing `ReserveRoom` command in `Venue.Rooms`, add this to `Venue.csproj`:

```xml
<PropertyGroup>
  <CratisProxiesOutputPath>$(MSBuildProjectDirectory)/../web/src/generated</CratisProxiesOutputPath>
</PropertyGroup>
```

Set every `CratisProxies*` property in the project file, or in `Directory.Build.targets` to share it between projects. Never use `Directory.Build.props`: the build package assigns its defaults after that file is read, so the output path, segments to skip, API prefix, library mode, incremental reuse, output deletion, output ownership and the two name-in-route switches set there are overwritten.

Run `dotnet build Venue.csproj`. The after-build target passes the compiled assembly to the generator; make its project dependencies available alongside the assembly. Normal discovery starts with commands, queries and typed identity details and follows referenced models. Under default conventions, import `ReserveRoom` from `./generated/Venue/Rooms/ReserveRoom` in a module beside `generated`. Inspect the payload, result and `/api/venue/rooms/reserve-room` route, then type-check the frontend. Snapshot and observable query methods generate different clients; generated React helpers follow the query kind and cardinality, not the read model's name.

## Match the running endpoints

The generator does not configure the server or validate the two sets of settings. For conventional model-bound routes, these are **paired examples**, not required settings. The runtime key prefix is `Cratis:Arc:GeneratedApis:`.

| Build property and example value | Runtime property and matching value | Effect |
| --- | --- | --- |
| `CratisProxiesApiPrefix=services` | `RoutePrefix=services` | Replace `api`. |
| `CratisProxiesSegmentsToSkip=1` | `SegmentsToSkipForRoute=1` | Drop `Venue` from both URL and conventional output path; default drops none. |
| `CratisProxiesSkipCommandNameInRoute=true` | `IncludeCommandNameInRoute=false` | Omit the final command name. |
| `CratisProxiesSkipQueryNameInRoute=true` | `IncludeQueryNameInRoute=false` | Omit the query method name (not its read-model type). |

Names are included by default and restored when skipping would cause conventional same-kind namespace conflicts. Explicit `[Path("/rooms/free")]` from `Cratis.Arc.Queries.ModelBound` replaces the conventional route, without adding the prefix; apply to the command type, query method or read model (method wins). Controller actions use ASP.NET routing attributes instead.

- **Transport:** `[QueryHttpMethod(QueryHttpMethod.Query)]` selects HTTP QUERY for a model-bound query; `Get` requests GET, `Auto` negotiates. A method overrides its read model. This selects the generated client default, not which verbs the host accepts; callers can use `setHttpMethod`.
- **Group:** for `[EndpointGroup("staff")]` endpoints set `CratisProxiesEndpointGroup=staff` and use the host port assigned to that group. By default only the default group is generated. Method overrides type, type overrides assembly. Give each generated group its own output tree.
- **Location:** in TypeScript read `ReserveRoom.sliceLocation`, or use `SliceLocation.ofType(ReserveRoom)` / `SliceLocation.of(command)` from `@cratis/arc/reflection`. The owning namespace after root matching or trimming supplies module / intervening feature segments / slice; short paths fill deepest first. An output folder alias does not become a module.
- **Backend location:** `CommandContext.SliceLocation` and `QueryContext.SliceLocation` (`SliceLocation` from `Cratis.Arc.Slices`, with `Module`, `Feature` and `Slice`) follow the same rules, with one exception: when a command's `Handle` method or a controller action is inherited, the proxy takes its location from the class that declares the method, while the runtime uses the concrete command or controller type. Declare such methods on the concrete type when both must agree. A multi-segment feature keeps its dots and `ToString()` joins the non-empty parts with `/`. While assembly-info generation is on (the default), the build writes a project's `NamespaceRoot` items and `CratisProxiesSegmentsToSkip` into assembly attributes; the skip count is written only when it is a non-negative whole number. Arc resolves the location from the command or read model type for model-bound endpoints and from the controller type for controller actions. It reads the attributes from the assembly that declares that type and falls back to the entry assembly only when that assembly declares neither. In a class library holding slices, set neither so the host's settings apply, or set exactly the host's roots and skip count. A `CommandContext` you construct resolves its location from the command type; a `QueryContext` you construct carries `SliceLocation.NotSet` until you set `SliceLocation = SliceLocation.For(readModelType)`.

## Choose outputs only when needed

These examples are MSBuild property assignments (e.g. `<CratisProxiesFramework>none</CratisProxiesFramework>` inside `PropertyGroup`).

- `CratisProxiesSkip=true` or `DisableProxyGenerator=true`: skip generation even with a destination. Leaving `CratisProxiesOutputPath` empty disables generation; `CratisProxiesSuppressOutputPathMessage=true` silences the empty-path notice.
- `CratisProxiesIncremental=false`: force discovery instead of reusing the fingerprint and recorded outputs under `$(IntermediateOutputPath)`. It does not disable the per-file write shortcut. For a damaged file, remove that generated file and rebuild.
- `CratisProxiesSkipOutputDeletion=false`: **recursively delete the entire output tree** before generating; use only on a disposable directory, with incremental reuse disabled for a forced reset. That removes every stale file, with or without a marker or a record of the previous build. Normally the build keeps the directory and removes a stale file only when it carries the generated marker and the previous build recorded it (see "What the build owns in the output tree"). `CratisProxiesSkipFileIndexTracking` is forwarded but not parsed; it cannot retain orphans.
- `CratisProxiesOwnsOutputDirectory=true` (default `false`): declare the output root generator-owned, so a stale proxy is removed when it carries the generated marker, without the previous-build record. Use only on a dedicated, generated-only directory, never a shared or frontend source tree. A barrel `index.ts` is still removed only when the build's state file records that the generator created it.
- `CratisProxiesUseSourceFileAsOutputFile=true`: group by C# source filename instead of per type when method debug info in an embedded or adjacent portable PDB identifies the document. Unresolved types (often enums) keep separate files.
- `CratisProxiesUseProxyFileSuffix=true`: write `ReserveRoom.proxy.ts`; update handwritten direct imports. Generated imports and barrels follow the suffix.
- `CratisProxiesSkipIndexGeneration=true`: skip writing folder `index.ts` exports. Keep handwritten barrels outside the output tree: skipping writes does not prevent cleanup.
- `CratisProxiesFileHeader=Venue contracts\n{fileName}`: emit comment lines with the generated filename substituted. Unset or empty uses `file_header_template` from `.editorconfig`, read only from `[*]`, `[*.cs]` and `[*.{…}]` lists with an exact `cs` entry such as `[*.{ts,cs}]` (`[*.{ts, cs}]`, path-specific and TypeScript-only sections are ignored); otherwise no custom header. `none` (any case) suppresses the fallback, not tracking metadata. An existing `index.ts` updated in place keeps its comments and gets no new header; only newly created ones get it. Full output deletion removes existing indexes, and orphan-directory cleanup can too. After changing the header, edit the header comment in surviving `index.ts` files by hand; deleting them to get the new header loses any handwritten lines they hold.
- `CratisProxiesLibraryMode=true`: also collect public concrete types, interfaces and enums from project assemblies even without endpoint references. Open generic definitions are not concrete model roots.
- `CratisProxiesEmitInterfaces=true`: render plain model shapes rather than decorated classes. Use for data-only contracts, not where query/identity deserialization needs constructors. Command/query clients themselves remain classes.
- `CratisProxiesClientValidation=server`: emit no generated client rule validators, so a request that reaches the server gets its validation messages from the server, resolved for the request (language, tenant). The mode only suppresses generated validators; it adds no server validation, and a validator Arc does not discover still does not run there. Use it when messages are localized or come from a message lambda. The default `mirrored` emits validators for the projectable rules; a blocking one stops the request in the browser and shows the wording fixed at build time (a literal message, or the client rule's default when the server message is a lambda). Before switching, remove application imports of the generated validator classes, then rebuild. Required-property and required-query-parameter checks, route argument checks and handwritten client validators still run in both modes and can still stop a request in the browser. `mirrored` and `server` are the only values.
- `CratisProxiesFramework=none`: omit React helpers but retain executable Arc client classes; default is React.
- `CratisAvailabilityManifest=$(MSBuildProjectDirectory)/obj/availability.json`: export discovered command/read-model parts, slice locations and availability gates for tooling. This does not enforce access. `CratisAvailabilityTree=<file>.ts` writes the typed `availability` tree for `useAvailability` (`cratis-arc-react-bind-slice`); `--check` compares it.

## What the build owns in the output tree

- **Generated files** carry a `// @generated by Cratis` marker line. When a command, query or type is renamed or removed, the next build deletes its stale file only when all of these hold: the file is a `.ts` file that still carries the marker, the previous successful build of the project recorded it as its output (only in the default mode; with `CratisProxiesOwnsOutputDirectory=true` the record is not required), and this build does not produce it. Files without the marker are never deleted as stale. With `CratisProxiesIncremental=false`, or after that record under `$(IntermediateOutputPath)` is lost (a cleaned `obj`, a fresh checkout), stale files stay: delete them by hand. These conditions apply while the build keeps the output tree, which is the default. With `CratisProxiesSkipOutputDeletion=false` the whole tree is deleted before generating, so stale files go with it whatever their marker or record. There is no separate tracking index in the frontend to create, commit or repair.
- **One output tree per generating build.** Give each generating project (and each endpoint group) its own output directory; a build that regenerates from scratch (`CratisProxiesSkipOutputDeletion=false`) deletes the whole tree, including another build's files.
- **`index.ts` is merged.** Unless `CratisProxiesSkipIndexGeneration=true`, the build merges the `index.ts` of each folder it generates a file into, and of folders whose `index.ts` the previous build recorded; other folders are left alone. There it adds an `export * from './<file>'` line for every generated file in the folder. In a barrel recorded as generator-created, it removes re-exports of removed proxies and relative `export * from` lines whose targets no longer exist. It checks relative targets inside the barrel's own folder, so even `export * from '../Shared'` is checked for `Shared.ts`, `Shared.tsx` or a `Shared` subfolder with its own index there. In a handwritten barrel, stale-export cleanup prunes only direct re-exports of removed proxies that no longer resolve to another module. Kept lines that are not `export * from` (imports, comments, named exports) are moved above the exports and blank lines are dropped. Re-export a parent or sibling folder from a barrel outside the output tree.
- A handwritten file is not exported automatically: add its `export * from` line yourself; the build then keeps it.
- **Only a barrel the generator created is deleted.** When a stale generated file leaves a folder that then holds no other `.ts`/`.tsx` file and no subfolder, the build deletes that folder's `index.ts` only if the generator created it and it holds nothing but comments and generated exports, then the folder when it is empty. A handwritten barrel is never deleted; neither is one with any other line. Barrels you wrote yourself still belong outside the output tree.
- **A surviving barrel loses only the removed exports.** When the last generated file leaves a folder but its `index.ts` survives, the build removes only direct re-exports of removed proxies that no longer resolve to another module.

## Map namespaces and types

Add only the needed MSBuild items. `Include` identifies the item; the named metadata configures generation.

```xml
<ItemGroup>
  <NamespaceRoot Include="rooms" Namespace="Venue.Rooms" Folder="rooms" />
  <TypeToTsType Include="seat-count" TypeName="Venue.Contracts.SeatCount" TsType="number" />
  <TypeToTsType Include="price" TypeName="Venue.Contracts.Price" TsType="Price" Package="@venue/money" />
  <AssemblyToPackageMapping Include="shared" Assembly="Venue.Shared" Package="@venue/shared" />
  <ExcludeType Include="scratch" TypeName="Venue.Contracts.Scratch" />
  <ExcludeNamespace Include="internal" Namespace="Venue.Internal*" />
</ItemGroup>
```

The longest matching namespace root redirects its subtree; `Folder=""` strips that prefix without replacing it. A root's `Namespace` decides both the output folder and the slice location of commands and queries; its `Folder` changes only the output path. Roots never change URLs. A `TypeToTsType` mapping is checked ahead of the built-in mappings wherever a type goes through that lookup; it cannot target one property. Enums and dictionaries are resolved before the lookup, a concept is looked up by its underlying value type rather than its own name, and dictionary keys use only the built-in mappings. An item without `TypeName` or `TsType` is skipped with an "ignoring unusable --type-to-ts entry" warning in the build output. Map only to a compatible wire shape; omit `Package` for inline TypeScript types, supply it for imported names. A `ConceptAs` class hydrates itself. Any other imported class that wraps a scalar needs a `JsonConverter<T>` registered with `JsonSerializer.registerConverter` at client startup (see `cratis-fundamentals-concept`), unless one is already registered: Fundamentals ships converters for its own `Guid`, `DateOnly`, `TimeOnly` and `TimeSpan`. Without a converter, deserialization calls the class's no-argument constructor and ignores the wire value, so the result does not hold the sent value. Assembly mappings reuse exports from a client package rather than emitting copies. Exclusions remove unwanted types/subtrees; compile callers to catch missing dependencies. No special setting is needed for indirect scalar concepts: a record derived via an intermediate `ConceptAs<string>` record maps to the underlying string.

Built-in mappings, used unless a `TypeToTsType` item replaces them:

| C# type | TypeScript type |
| --- | --- |
| `byte`, `sbyte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong`, `float`, `double`, `decimal` | `number`. A `long`, `ulong` or `decimal` beyond what a JavaScript number holds exactly loses precision in the browser; send such a value as a string concept. |
| `string`, `char`, `Uri` | `string` |
| `bool` | `boolean` |
| `DateTime`, `DateTimeOffset` | `Date` |
| `Guid`, `DateOnly`, `TimeOnly`, `TimeSpan` | The type of the same name from `@cratis/fundamentals` |
| `Point`, `LineString`, `Polygon` from `Cratis.Geospatial` | The type of the same name from `@cratis/fundamentals` |
| `object`, `JsonNode`, `JsonObject`, `JsonDocument` | `Record<string, unknown>` |
| `JsonArray` | `Record<string, unknown>[]` on a generated property: it is treated as a collection of that shape |

## Compare output or inspect validation without publishing

Use the packaged executable directly with the same compiled input and generation arguments as the build. In these shell examples `generator` is the absolute path to `Cratis.Arc.ProxyGenerator.Build.dll` from the build task directory; `assembly`, `out` and `scratch` are absolute paths, `scratch` being a disposable directory. This is not a globally installed CLI.

```sh
dotnet "$generator" "$assembly" "$out" --skip-output-deletion --check
dotnet "$generator" "$assembly" "$scratch" --validation-report=json --validation-report-file="$PWD/validation.json"
```

For a drift gate use a dedicated output root: `--check` ignores the incremental record and checks marked files throughout the root as owned output. It can report an `obsolete` file that a normal incremental build leaves alone because its state does not record that file. Confirm ownership before removing it. Build the input with `-p:CratisProxiesSkip=true` first so the build does not repair the evidence. That build runs no generator, so take the exact arguments from the generator command in a normal-verbosity log (`dotnet build -v:n`) of an earlier generation-enabled build, or of a separate build whose `CratisProxiesOutputPath` is a disposable directory. The build runs the generator from the build task directory, so make any relative paths in the logged command absolute (or replay from that directory). Pass the options the build passes, or the check compares against output the build never writes. `CratisProxiesSegmentsToSkip` is the optional third argument, directly after the output path and before any switch: `dotnet "$generator" "$assembly" "$out" 1 --check`. Everything else is a switch: `--project-directory=<project folder>` for header resolution, plus one for each setting you use, such as `--endpoint-group=<group>` (it changes which endpoints are discovered), `--file-header-base64=<Base64 of CratisProxiesFileHeader>`, `--use-proxy-file-suffix`, `--api-prefix=<prefix>`, `--framework=none`, `--client-validation=server` and repeated `--namespace-root=<Namespace>=<Folder>`. The usage text the generator prints without arguments is only a summary and omits some switches. `--check` writes and deletes nothing, including the availability manifest, but it is not a sandbox: it loads the assembly and runs validator constructors, so use only trusted inputs. It prints one `missing: <path>`, `changed: <path>` or `obsolete: <path>` line per finding (relative to the output, `/` separators) and then a summary line; a clean run prints `Proxies are up to date.`. Exit `0` is clean and `2` is drift. Exit `1` is a failure: with fewer than two positional arguments the generator prints its usage text on stdout; other usage, loading and comparison failures it handles print `error: <message>` on stderr. Treat only `2` as stale proxies and any other non-zero exit, whatever its output, as a failed check. Separately use `--validation-report=text` for human inspection or `json` for tooling; a report run still writes proxies to its output tree (and deletes that tree first unless `--skip-output-deletion` is passed), so point it at `scratch`, never at `out`. It also writes the availability manifest and tree, so omit `--availability-manifest` and `--availability-tree` or point them into `scratch`. A `--validation-report-file` inside the proxy output tree is rejected with exit 1, so write it elsewhere. Combining `--check` with a report option is a usage error (exit 1); run them as two invocations. Both ignore `--state-file`. For direct **writing** calls pass `--skip-output-deletion` to avoid wiping the destination and optionally `--state-file=/absolute/path/to/state.json` outside it for incremental generation.

Client rules for a command property or a model-bound query parameter come from, in order:

1. The rules of the model's validator.
2. Plus the rules of the member's concept validator (identical rules appear once).
3. Data annotations, only when neither of the above contributed a rule the generator can extract for that member. An annotation on a member that has such a rule is not projected; a validator rule that cannot be extracted does not displace it. For a model-bound query the annotations can sit on the property of the matching argument model or directly on the method parameter; when both yield a rule for the same member, the argument model's annotations are used and the parameter's are not.

The generator uses one validator per model, never a combination. Two validators deriving from `CommandValidator<T>`, `QueryValidator<T>` or another discoverable base for the same model fail generation with "Multiple validators for …": merge them into one. When the model has none of those, the generator falls back to a validator that is not discoverable, such as a bare FluentValidation `AbstractValidator<T>`. Arc does not discover that one on the server, so the client carries rules Arc never runs; such a rule stops the request in the browser when its severity is one the client blocks on. Derive from `CommandValidator<T>` or `QueryValidator<T>` so both sides agree (`cratis-arc-validate-command`). Edge case, controller queries: annotations placed directly on action parameters are a fallback for the whole query, not per parameter. They are projected only when everything else yields no rule at all: no rule from the matching argument model's validator, none from its annotations and none from the concept validators of the action's parameters. Concept rules are inferred only when a matching argument model exists, so without one the direct annotations are always the source.

A projection report lists what can be projected, also when `CratisProxiesClientValidation=server` suppresses the validators.

Projected literal rules (e.g. required, lengths, comparisons, regex) provide client feedback. Conditional rules, arbitrary predicates and injected-data checks remain server concerns. A clean projection report is not proof the command will execute. After changing a backend contract regenerate rather than patching the client.

## Not supported in this SDK

- Separate logical discovery namespace, independent conventional layout/route skip counts, configurable import extensions, or orphan retention: use CLR namespaces, layout roots, a compatible frontend resolver and separately archived output respectively.
- Generator override for ambiguous command result shapes or client compatibility profile: declare a concrete backend result and compile the generated client against the consuming packages.
- Server metadata publication, client-only source-binding inference, metadata drift check, adapter publication or endpoint-options resource: configure and test actual host registrations; compare a generated route to a live endpoint.
- Manifest-fed renderer, public staged source pipeline, watch/poll controls: invoke the compiled-assembly generator through builds; trigger builds from the development watcher if needed.
- Companion API description or Screenplay export from this target: use separate tooling for those artifacts.

## Common mistakes

- Building only the frontend after changing a backend contract: rebuild the configured endpoint project first.
- Editing generated payloads or routes: correct the contract or generator settings and regenerate.
- Adding roll-forward or runtime settings because the backend targets a newer .NET than the generator was built for: none is needed. For a compatible newer target framework the build by default runs the generator with roll-forward to the latest installed major runtime; it is not pinned to the project's target runtime.
- Using two closed instantiations of one generic model, such as `Page<Order>` and `Page<Invoice>`: both generate as `Page` in the generic's folder. Generation fails with "Duplicate type names detected"; with `CratisProxiesUseSourceFileAsOutputFile=true` that check is skipped, but both declarations are combined into one file under the same name `Page`, so the TypeScript does not compile. Declare a non-generic type with its own properties for each shape; deriving from the closed generic still generates the generic.

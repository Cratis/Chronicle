---
name: cratis-arc-generate-proxies
description: Use when generating or updating typed clients from Arc backend operations, configuring generator inputs (output path, file naming, the client validation mode that lets the server word or localize validation messages) or diagnosing stale files and route mismatches. Not for consuming a generated hook in a view (use cratis-arc-react-bind-slice) or authoring the validation rules themselves (use cratis-arc-validate-command).
---
<!-- cratis-ai-managed: skills/cratis-arc-generate-proxies/SKILL.md -->

# Generate the typed client

Generate the client from the backend that owns the contract. A proxy knows the operation's route, client-supplied arguments and response shape. A command sends an invocation; a snapshot query fetches a result; an observable query subscribes for updates. Generation does not expose an endpoint, grant permission or make a query provider support paging.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

## Default path

1. Start with a declared, registered backend operation. Identify its owning project, served route and client-visible result. Example names are illustrative: a snapshot of Available Rooms should generate a query, not a command or a subscription.
2. Configure that project's native generator with its complete discovery scope and a dedicated output directory in the frontend source tree. Run generation before compiling the frontend. Look for the changed operation and its reachable models there.
3. Import the generated client and type-check the frontend. Check that the arguments exclude injected services, the result has the expected cardinality and the generated route matches the host. For a 404, before changing caller code, compare the generated route's prefix, namespace trimming and operation-name inclusion with the host's endpoint mapping, and fix both sides together. Then check the deployment prefix separately: a conventional generated route already starts with the route prefix, and the React host's `apiBasePath` is prepended at runtime only when the app is served under a sub-path (`/portal` + `/api/rooms/…` → `/portal/api/rooms/…`). Never repeat the route prefix in `apiBasePath`; for that and the rest of the runtime setup use `cratis-arc-react-bind-slice`.
4. Make regeneration part of the build. After a contract change regenerate and fix the affected callers, not the generated files. If output is missing, check discovery scope, endpoint group, exclusions and whether generation was enabled on the owning project.

## Capability catalog

Use only the controls listed in the project reference. The following choices are conditional, not settings to add to every project.

- **Input scope:** select the owner and all its artifact dependencies, not the frontend project.
- **Output directory:** publish generated client files where the consumer can compile them.
- **Build integration:** run generation after the backend declarations are available and before checking the consumer.
- **Disable generation:** skip client publication for backend-only builds.
- **Suppress the disabled-generation notice:** keep intentionally backend-only build logs quiet.
- **Incremental state:** disable reuse when diagnosing stale build inputs.
- **Logical namespace:** set a stable discovery root when the source folder or package is not the public namespace.
- **Route prefix:** align the generated URL base with the registered endpoint.
- **Route trimming:** remove leading logical segments when the host does so.
- **Command name in route:** omit it only when the host maps the command without it.
- **Query name in route:** omit it only when the host maps the query without it.
- **Query HTTP method:** align the generated transport with methods exposed by the host.
- **Endpoint group:** generate a named group's surface instead of the default group's.
- **Layout trimming:** shorten generated paths; this need not use the same count as route trimming.
- **Namespace roots:** redirect selected logical subtrees into named output folders.
- **Source grouping or co-location:** choose when feature files should travel together; keep generated and handwritten filenames distinct.
- **Proxy filename suffix:** distinguish generated modules when their names would collide.
- **Barrel suppression:** omit generated folder indexes when the application owns its exports.
- **Stale-file retention:** override cleanup only when removed operations' output must be retained.
- **File header:** add the required project notice to generated modules.
- **Import specifiers:** include runtime file extensions for native module resolution.
- **Wire types:** check how a contract type travels before using it. Enum representation, the type identifier a polymorphic member needs on every implementation, date and time text formats and the precision a browser loses on large integers and decimals are fixed per SDK. The mapping is in the language reference of this skill or of `cratis-arc-declare-command`.
- **Type mapping:** replace one generated type with a chosen client type, importing it when necessary.
- **Package mapping:** reuse a published set of types rather than generating local copies.
- **Type exclusions:** omit selected types from publication.
- **Namespace exclusions:** omit a whole internal subtree.
- **Extra model roots:** publish data types not reached by an endpoint when consumers need shared contracts.
- **Model interfaces:** generate plain shapes rather than classes only when runtime hydration is not needed.
- **Scalar concept subclasses:** preserve scalar wire values for indirect concept wrappers.
- **Framework-free output:** omit React hooks for consumers that only need the client classes.
- **Response override:** resolve statically ambiguous command returns before publishing a typed result.
- **Client compatibility:** validate the target client profile before writing output.
- **Availability manifest:** export availability metadata when the consuming tooling needs it.
- **Server metadata:** publish inferred bindings alongside the proxies when the server imports them.
- **Client-only inference:** infer those bindings without publishing a server module.
- **Metadata check:** compare the server metadata module to current source without writing proxies.
- **Proxy check:** compare committed artifacts without writing when the SDK provides a drift check. Read its reference for which paths the check owns, which outputs it compares, and whether drift changes the exit status. A write preview alone may exit successfully when output differs.
- **Validation projection report:** inspect which rules travel to the client separately from drift checking.
- **Client validation mode:** stop emitting generated client rule validators when validation messages must be worded per request by the server's own validation.
- **Watch:** regenerate after relevant source edits during development.
- **Watch polling:** tune or disable periodic fallback scans when their cost matters.
- **Manifest input:** use the lower-level renderer only when build tooling already supplies a validated client description.
- **Programmatic source pipeline:** analyze, render or publish separately when integrating custom build tooling.
- **Adapter publication:** generate server registrations alongside the proxies when the SDK requires a shared catalog.
- **Companion outputs:** publish an API description or Screenplay metadata only when needed in addition to the client.

- **Endpoint options resource:** publish the same routing options as the generator when manual build tooling needs the host’s startup consistency check.
- **Slice location:** use generated module, feature and slice metadata for diagnostics rather than parsing client filenames.

## Inspect the generated surface

- **Build diagnostics:** a declaration the generator or its analyzer cannot describe is reported with a stable code. Look the code up in the language reference and fix the declaration; never suppress it or hand-edit the output.
- **Commands:** inspect the payload, route, projected validation and typed response. Client checks improve feedback; server validation remains authoritative.
- **Queries:** inspect the parameters, result model and snapshot or observable base. For React output, use the generated hook signature: snapshot hooks fetch or perform again; observable hooks subscribe. Conditional and suspense helpers control when a query runs and how loading is surfaced.
- **Collection queries:** paging and sorting helpers describe client requests, not a promise of server-side paging. Observable collections may also expose a change stream for incremental updates.
- **Models:** inspect wire names, nested models, scalar concepts, enums and identity detail shapes in the generated imports. For a missing or incorrectly hydrated field, fix the declaration or type mapping and regenerate.

For generated React query hooks, read the tuple in order. Use the parameter object when the operation takes arguments:

| Query | Hook | Result |
| --- | --- | --- |
| Snapshot | `use`, `useSuspense` | Result, perform, set sorting |
| Snapshot collection | `useWithPaging`, `useSuspenseWithPaging` | Result, perform, set sorting, set page, set page size |
| Observable single | `use`, `useSuspense` | Result |
| Observable collection | `use`, `useSuspense` | Result, set sorting |
| Observable collection | `useWithPaging`, `useSuspenseWithPaging` | Result, set sorting, set page, set page size |
| Observable collection | `useChangeStream` | Added, replaced and removed items; accepts arguments, optional key selector and optional sorting |

For the view that consumes these files, use `cratis-arc-react-bind-slice`.

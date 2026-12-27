---
name: cratis-chronicle-select-client
description: Use when selecting a Chronicle dependency for an application or a wire-protocol tool. Not for choosing an HTTP command or query host (use cratis-arc-select-backend-sdk).
compatibility: The chosen language toolchain and access to the intended kernel.
---
<!-- cratis-ai-managed: skills/cratis-chronicle-select-client/SKILL.md -->

# Choose the Chronicle client for the workload

Choose by **which process performs the operation**, not by the language of its caller. If a dispatch screen asks a service to record a shipment, the service needs the client; the screen does not. Domain names here are illustrative.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

## Default: use the application client

1. Identify the service or worker that will append, read, or observe events. Add the application client to that project's dependencies. Let it supply its compatible wire contracts; do not independently override them.
2. Resolve dependencies and compile or load the client entry point. This checks the package selection, not the connection. For connection setup, use `cratis-chronicle-connect-application`.
3. Exercise the **required operation** against the intended kernel in a disposable namespace. For a writer, check the append result; for an observer, verify delivery of a test event. If the operation reads projected state, use a bounded wait to verify the expected read-model value separately: append success does not prove projection completion. If the operation is rejected, check the client/kernel pairing before deploying.

## Selection catalog

- **Application client** — choose this for event-store operations and live observers; installing message definitions alone does not connect or register a worker.
- **Host integration** — when an existing host owns the client lifecycle, use its supported registration and dependency set rather than starting a second standalone client.
- **Combined Arc and Chronicle dependency** — when Arc owns the host and the application is event-sourced, choose the single combined dependency that brings Arc, its Chronicle integration and the application client; do not add the client separately beside it. Your language reference names that dependency, or states what to use where the SDK has none; host setup is in `cratis-arc-host-application`.
- **Wire contracts** — choose these alone for a tool inspecting or encoding protocol messages. A serialize/decode round trip tests the message shape, not kernel acceptance. Where a language has no application client, the contracts are for offline inspection only; send application work to the owning service.
- **Test support** — the in-process testing dependency belongs in the specification project only, never in the service; selecting and using it is covered by `cratis-specifications-exercise-backend`.
- **Service boundary** — when the calling process has no application SDK or does not own the operation, call the owning service instead of implementing an application client with generated stubs.
- **Dapr or Wolverine** — no released Chronicle package integrates with either; do not add or assume one. Bridge from the service that owns the events: have the kernel deliver them to an HTTP receiver as a webhook (`cratis-chronicle-publish-contract`), or call the other system from a reactor (`cratis-chronicle-react-to-fact`). In a Marten and Wolverine (Critter Stack) application, both may stay live while Chronicle takes over chosen workloads; bridge them explicitly. To trace what to move, see `cratis-modeling-trace-existing-behavior`.

## What differs from the .NET client

No client outside .NET is a full copy of the .NET client. Before committing a feature to another language, confirm it in that language's reference for the feature's skill, then exercise it against the intended kernel in a disposable namespace.

| Language | Application client | How artifacts get registered |
|---|---|---|
| .NET | Yes | Discovered from the entry assembly, its project references and the package references whose names match the configured prefixes (`Cratis` by default) |
| TypeScript (Node) | Yes | Class-decorated artifacts in imported modules; importing also covers a read model mapped only on properties with legacy decorators. The client scans files only when run from TypeScript sources, under Vitest or with discovery patterns set; compiled JavaScript gets no scan by default. A standard-decorated read model mapped only on properties is known before an instance is constructed only when it is an exported class in a scanned file, carries a class decorator or is registered explicitly |
| Kotlin and Java | Yes, one JVM client | Classpath scan, which can be narrowed to named packages |
| Go | Yes, but not at a stable major release: the API may change and a feature is supported only in its documented shape | Only types the code registers; no package scan, but handler methods are discovered on a registered type |
| Elixir | Yes | Scan of the modules of the OTP application named to the client; with none named, only modules already loaded |
| Python | Yes, experimental and installed from GitHub | Decorated classes in modules already imported, or an explicit `Artifacts.discover(...)` or `Artifacts.of(...)`; see the Python reference |

Never assume .NET-style assembly discovery in another language; registration details are in `cratis-chronicle-connect-application`.

Aggregate roots are not part of any Chronicle client. They come from Arc's Chronicle integration, and only where that language's reference in `cratis-arc-declare-command` describes them. Everywhere else, follow that language's reference in `cratis-chronicle-protect-decision`: decide from a protected reducer, projection or decision read only where that reference supports it; otherwise read the complete relevant history and guard the append on it, because an ordinary model read does not return the history position a guard needs. Either way, do not re-implement an aggregate base class on top of the client.

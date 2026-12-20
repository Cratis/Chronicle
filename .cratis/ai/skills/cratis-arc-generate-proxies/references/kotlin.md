<!-- cratis-ai-managed: skills/cratis-arc-generate-proxies/references/kotlin.md -->
# Generate TypeScript proxies from Kotlin contracts

Apply the Arc plugin to the backend module, not the UI. It applies Kotlin/JVM and KSP, configures the JVM 17 toolchain, and manages `io.cratis:arc` and `io.cratis:arc-ksp`. Names below are illustrative.

```kotlin
// build.gradle.kts
plugins { id("io.cratis.arc") }

cratisArc {
    proxies { outputDirectory.set(layout.projectDirectory.dir("../ui/src/generated")) }
}
```

Run `./gradlew generateArcProxies` in the owner, or `./gradlew :rooms:generateArcProxies` from a multi-project root, before type-checking the UI. `build` already depends on generation. The task waits for KSP, compiled main classes and resources, then merges manifests from main output and the compile and runtime classpaths; it does not call a live host. Include artifact-producing modules as backend dependencies. `moduleName` defaults to the Gradle project name; use `cratisArc { moduleName.set("RoomService") }` for a stable, unique manifest identity, not for changing package paths or filtering dependencies.

Generation is enabled by default but skipped without an output directory. For a backend-only build with a configured directory, use `cratisArc { proxies { enabled.set(false) } }`. This does not disable compilation or the host consistency check.

## Match host routes

Only change the relevant conventions for your host. These examples are independent; omitting operation names requires routes that remain distinct. The Spring properties in the last column are relative to `cratis.arc.endpoints.`.

| Inside `cratisArc { endpoints { … } }` | Effect and default | Spring property |
| --- | --- | --- |
| `routePrefix.set("service")` | Prefix conventional URLs; default `api`. | `route-prefix` |
| `segmentsToSkip.set(2)` | Drop leading package segments from conventional URLs; default zero. | `segments-to-skip-for-route` |
| `includeCommandNames.set(false)` | Omit command name; included by default. | `include-command-name-in-route` |
| `includeQueryNames.set(false)` | Omit query name; included by default. | `include-query-name-in-route` |
| `enableQueryHttpMethod.set(false)` | Disable RFC QUERY selection for snapshots; normally enabled alongside GET. Not valid for query arguments requiring shared model validators. | `enable-query-http-method` |

`writeArcEndpointOptionsResource` packages `META-INF/arc/endpoint-options.json` in main resources even if proxies are skipped. The Spring Boot starter checks the five values against runtime configuration at startup and rejects mismatches. Align both sides rather than editing a generated URL.

## Wire types

How scalars, dates, enums, polymorphic types and maps travel as JSON and appear in TypeScript, and how to keep the JSON mapper aligned, is in [kotlin-wire-types.md](kotlin-wire-types.md). Read it before putting an enum, an interface-typed property, a `Map` or a `long`/decimal value in a contract.

A failed build reports `ARCKSP` codes; [kotlin-diagnostics.md](kotlin-diagnostics.md) lists every code with its cause and fix.

## Organize and reuse client types

Inside `cratisArc { proxies { … } }`, select options as needed:

| Example | When to use it |
| --- | --- |
| `segmentsToSkip.set(2)` | Drop leading package segments from output directories, not routes. Both skip counts are nonnegative and default to zero. |
| `useProxyFileSuffix.set(true)` | Emit `Room.proxy.ts` rather than `Room.ts` to distinguish generated modules. |
| `removeStaleGeneratedFiles.set(false)` | Keep obsolete generated files; normally they are removed. Prefer a dedicated output directory and leave cleanup on. |
| `mapType("rooms.RoomCode", "string")` | Use an unimported TypeScript type matching the wire representation. Explicit mappings precede built-ins. |
| `mapType("rooms.Seat", "Seat", "@venue/seating")` | Use a named export from a client dependency instead of generating that type. Raw `typeMappings.add("rooms.Seat=Seat=@venue/seating")` is equivalent. |
| `mapPackage("rooms.shared", "@venue/contracts")` | Import models under this package by simple name. Equivalent to `packageMappings.put("rooms.shared", "@venue/contracts")`; longest matching package wins. |

Keep models requiring generated shared validators local; external mapping of such a model fails generation. Models normally come from the graph reachable from commands and read models. To publish an additional model and its reachable types (even in a module without operations), mark a public top-level concrete class, enum, interface or concept as a root:

```kotlin
import io.cratis.arc.artifacts.ExportedType

@ExportedType
data class RoomCapacity(val seats: Int)
```

## Direct manifest input

Only for custom build tooling that already produces manifests: invoke the JVM main class with the generator and its dependencies on the launch classpath, and manifest directories or JARs on a separate input classpath. For example:

```sh
java -cp "$GENERATOR_CLASSPATH" io.cratis.arc.gradle.GenerateArcProxiesCli \
  --manifest-classpath "$MANIFEST_CLASSPATH" --module-name RoomService \
  --output-directory ../ui/src/generated --endpoint-options-output build/arc-resources
```

`--manifest-classpath` is repeatable and accepts platform path-separated entries. `--output-directory` is required. Package the optional endpoint-options output directory as main resources for startup checking; avoid making resource processing depend on generation if generation already depends on classes. CLI equivalents of the endpoint controls are `--route-prefix`, `--route-segments-to-skip`, `--include-command-names`, `--include-query-names`, `--enable-query-http-method`. Layout and cleanup use `--proxy-segments-to-skip`, `--use-proxy-file-suffix`, `--remove-stale-generated-files`. Pass each flag and value separately (booleans `true` or `false`); repeat `--type-to-typescript` with `JVMType=TSType[=npmPackage]` or `--package-to-npm` with `jvm.package=npmPackage` for mappings.

## Not supported in this SDK

- No disabled-notice suppression, generator incremental-state switch, watch mode or polling control. Use Gradle task orchestration; regenerate into a fresh dedicated directory to diagnose stale results.
- No logical namespace override, endpoint-group selector, namespace-root remapping, slice-location override or source-file grouping. Use module boundaries, actual Kotlin packages and the separate route/layout trimming controls.
- No barrel suppression, custom header or import-extension switch. Keep generated files together and put application re-exports and module-resolution configuration in the consumer.
- No type/package exclusion filters or bulk library mode. Limit artifact roots or map to compatible client types/packages. No interface-only emission or indirect scalar concept subclass switch; keep generated hydratable models or explicitly map a compatible wire type.
- No framework-free generation or response override setting. Use the generated client surface and give the backend a discoverable concrete result contract.
- No client-profile preflight, availability export, server binding module, client-only binding inference, metadata/proxy check mode or validation-projection report. Use compiled manifests, startup route checking, regenerate and compare tracked outputs, then type-check and test the client.
- No separate public source-analysis/render/publication pipeline, adapter publication or configurable companion outputs. Use the Gradle task or manifest CLI and package the generated client separately if needed.

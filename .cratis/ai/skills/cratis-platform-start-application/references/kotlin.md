<!-- cratis-ai-managed: skills/cratis-platform-start-application/references/kotlin.md -->
# Start a Kotlin application

## Contents

- Prerequisites
- What the scaffold contains
- Run
- Smoke check
- Databases
- Add the first real slice
- When a step fails
- Not supported in this SDK

## Prerequisites

- **The JDK the generated Gradle toolchain asks for, with `JAVA_HOME` pointing at it.** The toolchain
  does not download one, so any other JDK on its own fails with
  `Cannot find a Java installation ... matching: {languageVersion=...}`.
- **No Gradle install.** The scaffold ships the Gradle wrapper (`./gradlew`, `gradlew.bat` on Windows);
  the first build downloads Gradle, then the plugins and dependencies from Maven Central and the Gradle
  Plugin Portal, so it needs network access.
- **Node.js** in the range the generated README states, and Yarn (through `corepack enable`) for the
  frontend.
- **Docker with the Compose plugin.** `run.sh` also needs a bash shell.

`cratis new --language kotlin -n MyApp` creates a Spring Boot backend built with Gradle's Kotlin DSL and
the React and Vite frontend. Its `.cratis/ai.json` selects `cratis/application/kotlin` with languages
`kotlin,typescript`. The post-creation steps mark `gradlew` and `run.sh` executable.

## What the scaffold contains

`-n MyApp` becomes the Gradle project name, `spring.application.name` (which the client sends to
Chronicle as its program identifier), the Arc module name, the event store name and the entry point
`MyAppApplication`. The Kotlin package stays `com.example`.

| Path | What it is |
| --- | --- |
| `build.gradle.kts` | Applies the Arc Gradle plugin `io.cratis.arc` with Kotlin, KSP and Spring Boot; depends on `io.cratis:cratis`, the one dependency for Arc, its Spring Boot wiring and the Chronicle client |
| `src/main/resources/application.properties` | `spring.application.name`, `cratis.arc.endpoints.segments-to-skip-for-route=5`, `cratis.chronicle.event-store` |
| `src/main/kotlin/com/example/ChronicleConfiguration.kt` | The `ChronicleOptions` bean: the explicit artifact list (`KnownClientArtifacts`) and the default read-model sink |
| `src/main/kotlin/com/example/somemodule/somefeature/` | The sample slices: `SomeId` and `SomeName` concepts; `registration/Registration.kt` with the `Register` command, the `Registered` event it returns and a reactor that logs it; `listing/Listing.kt` with the `Listing` read model, its `ListingReducer` and the `all` query pinned to `/api/listings` with `@Path` |
| `SomeModule/SomeFeature/` | The React pages over the generated proxies |
| `.frontend/` | Vite and TypeScript configuration; the `Api/*` import alias points at `build/generated/arc-proxies` |
| `build/generated/arc-proxies/` | Generated TypeScript proxies; git-ignored and rewritten by every build, so never edit them |
| `.yarnrc.yml` | `nodeLinker: node-modules`; keep it, because the frontend's TypeScript compiler cannot resolve Yarn Plug'n'Play installs |

The generated `cratisArc { }` block in `build.gradle.kts`:

| Setting | Generated value | What it does |
| --- | --- | --- |
| `moduleName` | the `-n` name | Names the Arc artifact manifest the build writes |
| `manageDependencies` | `true` | Adds `io.cratis:arc` and the `io.cratis:arc-ksp` processor at the plugin's own version, unless you declare them yourself |
| `endpoints.routePrefix` | `api` | First segment of every command and query route |
| `endpoints.segmentsToSkip` | `5` | Package segments dropped from routes, so `com.example.<module>.<feature>.<slice>` serves `/api/<command-or-query>` |
| `proxies.outputDirectory` | `build/generated/arc-proxies` | Where proxies are written; without it no proxies are generated |
| `proxies.segmentsToSkip` | `5` | Package segments dropped from proxy folders, so the frontend imports `Api/Register` |
| `proxies.removeStaleGeneratedFiles` | `true` | Deletes proxies whose command or query no longer exists |

Every other plugin option is in `cratis-arc-generate-proxies` (where installed). Retain the generated Gradle dependency
management, including both coroutines entries in `dependencyManagement`, so the runtime stays
compatible with the Cratis Kotlin client libraries.

## Run

In `MyApp`, once Chronicle reports `Healthy`:

```sh
yarn install
./gradlew build     # compiles, runs the Arc KSP processor, writes build/generated/arc-proxies
./gradlew bootRun   # backend on http://localhost:8080
```

Done when the backend logs `Chronicle artifacts registered with event store 'MyApp'`. Then run
`yarn dev` in a second terminal; Vite proxies `/api` and `/.cratis` to `http://localhost:8080`.

- **Build before Vite** after a fresh clone and after changing a command or query, because the proxies
  are git-ignored build output. `./gradlew generateArcProxies` compiles and regenerates them without
  the rest of the build.
- **Startup waits for Chronicle** up to `cratis.chronicle.registration-timeout` (30 seconds). If
  Chronicle is unreachable, the backend logs `Chronicle artifacts were not registered within …`, starts
  anyway and keeps registering in the background. A rejected connection (wrong credentials or an
  incompatible server) fails startup instead.
- **Bind and port.** Spring Boot listens on every interface; set `server.address=127.0.0.1` in
  `application.properties` to keep the backend local. If you change `server.port`, change both proxy
  targets in `.frontend/vite.config.ts` to match.
- **Other package managers.** Use the manual steps with `pnpm install` and `pnpm dev`, or with
  `npm install` and `npm run dev`. With `--packageManager none`, set up the frontend tooling yourself.
- **One terminal with Yarn.** `./run.sh` checks for `docker` and `java`, starts Compose, builds and
  runs the backend, and installs and starts the frontend with Yarn (falling back to npm). It ignores
  `--packageManager`, so use the manual steps for other choices, or run `./run.sh --no-frontend` and
  start the frontend separately. `--no-frontend` skips both frontend steps; any other argument
  exits `2`. The script runs `docker compose down` on exit, deleting events and read models except
  with SQLite. Use the manual steps and `docker compose stop` to keep the data.
- **Packaged frontend.** `yarn build` writes the production bundle to `src/main/resources/static`
  (git-ignored), which Spring Boot then serves on 8080. Run it after `./gradlew build` and before
  packaging the jar.

## Smoke check

Without a browser, with the backend running:

```sh
curl -sS -X POST http://localhost:8080/api/register \
  -H 'Content-Type: application/json' \
  -d '{"id":"'"$(uuidgen)"'","name":"Smoke test"}'
curl -sS http://localhost:8080/api/listings
```

The command returns `"isSuccess":true` and the backend logs `Registered: Smoke test`. The query
returns the listing in `data`, such as `[{"id":"…","name":"Smoke test"}]`; the reducer runs after
the append, so repeat the query once if the list is still empty. The same query also answers the HTTP
`QUERY` method with the body `{"arguments":{}}`.

## Databases

The application code is the same for every `--database` choice. Chronicle projects `Listing` into its
own store and the query reads it through `IEventStore.readModels.getInstances(Listing::class)`; there is
no storage dependency to add. Only the default read-model sink in `ChronicleConfiguration.kt` differs:
`WellKnownSinkTypes.MONGODB` for `mongodb`, `WellKnownSinkTypes.SQL` for the other choices.

The sink resolves in this order: the `cratis.chronicle.default-sink-type-id` property, then the
`CHRONICLE_SINK_TYPE` environment variable, then that generated constant. With `sqlite`, Chronicle's
files live in the named Docker volume `chronicle-data`, which `docker compose down` keeps and
`docker compose down -v` deletes. To switch databases after scaffolding, scaffold a scratch project
with the new `--database` and copy its `docker-compose.yml` and sink constant; existing local data
does not move.

## Add the first real slice

Copy the sample layout: Kotlin packages `com.example.<module>.<feature>.<slice>` (lowercase) and React
folders `<Module>/<Feature>/<Slice>/` at the project root. `ItemRenamed` and `ItemReducer` below are
illustrative names.

- **Keep slices at the sample's depth.** Routes and proxy folders drop five package segments, so a
  shallower or deeper package changes its routes. If you move `com.example` to a root with another
  number of segments, change `cratisArc.endpoints.segmentsToSkip`, `cratisArc.proxies.segmentsToSkip`
  and `cratis.arc.endpoints.segments-to-skip-for-route` together. When the build-time and runtime route
  settings disagree, startup fails with `Arc endpoint-options mismatch` and names the setting.
- **List every Chronicle artifact.** The `ChronicleOptions` bean replaces classpath discovery so the
  packaged jar registers exactly what `bootRun` does; `cratis.chronicle.artifact-packages` has no effect
  while it exists. Add each new event type, read model, reducer, reactor, projection, constraint,
  seeder, event migration or other Chronicle artifact to its `KnownClientArtifacts(...)`; one left out
  is never registered with Chronicle. List a class once even when it plays several roles. Arc commands
  and queries need no list, because the KSP processor finds them at build time.

  ```kotlin
  artifacts = KnownClientArtifacts(
      Registered::class,
      Listing::class,
      ListingReducer::class,
      RegistrationReactor::class,
      ItemRenamed::class,
      ItemReducer::class
  ),
  ```

- **Authentication comes before real slices.** The scaffold configures no authentication, and Arc
  rejects an unauthenticated call to any command or query without `@AllowAnonymous` with
  `An authenticated caller is required.` The samples are anonymous only for the demo; set up
  authentication with `cratis-arc-authorize-request` (where installed) instead of marking real operations anonymous.
- **Concept shape.** Implement Fundamentals `ConceptAs` (`fun value()`); Arc and Chronicle both read
  it as the plain value. Chronicle's `ConceptAs` is a deprecated alias of it: do not list both. Likewise `Listing`
  carries Arc's and Chronicle's `@ReadModel`, imported under aliases because the names clash. Concepts
  are covered in `cratis-fundamentals-concept`.
- **Artifacts are Spring beans.** Reactors, reducers, constraints and seeders are constructed through
  Spring with constructor injection whether or not they are annotated `@Component`.
- **Keep the Chronicle client `io.cratis:cratis` brings.** Do not declare
  `io.cratis:chronicle-spring-boot-starter` or `io.cratis:chronicle` yourself in this project: a
  separately requested client can resolve to one whose API and concept shapes differ from what Arc's
  Chronicle integration and the sample expect.

## When a step fails

- **`Cannot find a Java installation ... matching: {languageVersion=...}`:** install the JDK the
  message names and point `JAVA_HOME` at it.
- **`./gradlew: Permission denied`:** the post-creation step did not run; run `chmod +x gradlew run.sh`.
- **Vite cannot resolve an `Api/...` import:** run `./gradlew build`; the proxies do not exist yet.
- **Startup fails with `Arc endpoint-options mismatch`:** align `cratisArc.endpoints` in
  `build.gradle.kts` with `cratis.arc.endpoints.*` in `application.properties`, then rebuild.
- **A new event, reducer or reactor has no effect:** add it to `KnownClientArtifacts` in
  `ChronicleConfiguration.kt` and restart.
- **`An authenticated caller is required.`:** the command or query lacks `@AllowAnonymous` and the
  caller is not signed in; see Add the first real slice.
- **Startup fails with `NoSuchMethodError` from a coroutines class:** restore the generated
  coroutines dependency management in `build.gradle.kts`.
- **Port 8080 is taken:** set `server.port` and update both proxy targets in `.frontend/vite.config.ts`.

## Not supported in this SDK

- **`cratis-aspire`:** there is no Gradle app host. Use `cratis` and its Compose file, which also runs
  the Aspire dashboard for Chronicle's telemetry at `http://localhost:18888`.
- **`cratis-chronicle-console` and `cratis-chronicle-web`:** there is no Chronicle-only Kotlin template.
  Scaffold `cratis` and remove what you do not need, or add the Chronicle Spring Boot starter
  `io.cratis:chronicle-spring-boot-starter` to your own Spring Boot application (or the plain client
  `io.cratis:chronicle` for a console program), without Arc or a frontend; see
  `cratis-chronicle-connect-application` (where installed).
- **`--Framework`:** C# only. The Java level is the toolchain declared in `build.gradle.kts`.

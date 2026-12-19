<!-- cratis-ai-managed: skills/cratis-platform-start-application/references/csharp-topology.md -->
# Local topology of an application in C#


## Aspire

`cratis new cratis-aspire --language csharp -n MyApp` creates a solution with three projects:

| Project | Role |
| --- | --- |
| `MyApp` | The backend and frontend, laid out like the `cratis` template; `package.json` and `.frontend/` live here |
| `MyApp.Composition` | The Aspire app host: starts Chronicle (resource `chronicle`), the database container for PostgreSQL or SQL Server, and the backend (resource `backend`), and hands the backend its Chronicle and read-model connection settings |
| `MyApp.Infrastructure` | `AddServiceDefaults` (Cratis OpenTelemetry, health checks, service discovery, HTTP resilience) and `MapDefaultEndpoints` (`/health` and `/alive` in Development) |

There is no Compose file and no `--packageManager` parameter. Install the frontend dependencies and
run the app host from the solution folder:

```sh
cd MyApp && yarn install && cd ..
dotnet run --project MyApp.Composition
```

Open the dashboard link printed by the app host. Wait for Chronicle, the backend and the database
resource (if present) to be running; inspect their logs there if startup stalls. For the frontend,
run `yarn dev` in the `MyApp` project folder. Vite forwards to `http://localhost:5000`; if the backend
listens elsewhere, align the Vite targets with its listening address. Run the Demo registration and
list smoke check as for `cratis`.

- Choose the database in the scaffold command (`--database`). It decides the app host's containers
  and the backend's read-model packages and `AddCratis` configuration together, so to change it later,
  scaffold again with the other choice and move the slices over; do not rewire the app host by hand.
- Features stay in `MyApp`. Edit `MyApp.Composition` only to change which services start together or
  how their connections reach the backend; a new slice never needs a change there.
- Start the backend only through the app host: its `appsettings.json` has no Chronicle connection
  string, because the app host supplies it.
- Telemetry is exported only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set, which Aspire does for every
  project it starts.
- The app host adds no data volumes, so events and read models do not outlive the containers it
  starts. With SQLite, Chronicle writes to `chronicle-data` next to the solution, which survives.

## Chronicle only

Both templates use the Chronicle .NET client directly, without Arc, a frontend or proxies. The
`--database` choice changes only Chronicle's storage in `docker-compose.yml`; the code is the same for
every choice. Start Chronicle with `docker compose up -d` and wait for `Healthy` as in the default
path. Then run the smoke check for the template you selected:

- **`cratis-chronicle-console`:** `dotnet run` in a terminal. The program creates a `ChronicleClient`
  with the development connection, appends a `TestEvent` to the event store named after the project,
  and the reactor prints `Received event with message: Hello world!`. It then waits for a key, which
  fails when input is redirected, so run it in an interactive terminal. Each run appends another event.
- **`cratis-chronicle-web`:** `AddCratisChronicle` reads `Cratis:Chronicle:ConnectionString` and
  `Cratis:Chronicle:EventStore` from `appsettings.json`; `UseCratisChronicle` activates the client. Run
  `dotnet run` and wait for the host to report its listening address. At that address, `GET /`
  appends a disposable event; query `GET /projection` until the new event's source appears in the
  projected `TestProjection` instances with `Hello, Chronicle!`. The demo appends on `GET` for
  convenience; use `POST` for state-changing routes in the real application.

## When the repository grows beyond one project

The `cratis` scaffold is one project with its own solution file. When a second project joins it (a
specs project, a contracts project, another service), give each project its own folder beside the
others under the repository root, and move the shared settings to that root. The scaffold's project
compiles every `.cs` file below its own folder, so a project placed inside it is compiled twice; if it
must stay nested, exclude its folder with `DefaultItemExcludes` in the outer `.csproj`.

- **One place for package versions.** Add a `Directory.Packages.props` at the root with
  `ManagePackageVersionsCentrally` and `CentralPackageTransitivePinningEnabled` set to `true`, move
  the versions `cratis new` wrote into the `.csproj` to `PackageVersion` items there, and leave the
  `PackageReference` items without a version. Every project then builds against the same version of
  each listed package. Transitive pinning applies only to packages that have a `PackageVersion`
  entry, so add one for every Cratis package that arrives transitively and must stay aligned
  (`Cratis.Arc`, `Cratis.Chronicle`, `Cratis.Fundamentals`), not only for the ones referenced directly.
- **One SDK.** Add a `global.json` at the root that names the .NET SDK the scaffold targets, with
  `rollForward` set to `latestFeature`, so every machine and the build server use the same SDK line.
- **One solution file at the root** that lists every project. `cratis-aspire` already has its solution
  at the root, above its three projects.

Never keep a Cratis package version per project file; the projects drift apart.

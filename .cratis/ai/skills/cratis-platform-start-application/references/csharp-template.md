<!-- cratis-ai-managed: skills/cratis-platform-start-application/references/csharp-template.md -->
# Start an application from the template in C#

## Contents

- Prerequisites
- What the cratis template generates
- Scaffolding with dotnet new



C# offers all four templates. `MyApp`, `MyAppDbContext` and `OpenTicket` below are illustrative names;
`SomeModule`, `SomeFeature`, `Register` and `Listing` are the names the template itself generates.

## Prerequisites

- **.NET SDK** whose major version matches the generated `<TargetFramework>`. Before scaffolding,
  `cratis new <template> --language csharp --parameters` shows it as the only `Framework` choice; check
  `dotnet --list-sdks`. After scaffolding, the generated README names the SDK; for `cratis` and
  `cratis-aspire` it also names the Node.js range.
- **Docker with the Compose plugin** for `cratis`, `cratis-chronicle-console` and `cratis-chronicle-web`.
  `cratis-aspire` needs Docker only; its app host starts the containers.
- **Node.js and Yarn** for `cratis` and `cratis-aspire`: a Node.js release in the range the generated
  README states, and `corepack enable` so `yarn` uses the release `package.json` declares. The
  Chronicle-only templates have no frontend.
- **NuGet access.** `cratis`: versions live in `Directory.Packages.props` as major ranges (`Cratis` `25.*`)
  and are not pinned at scaffold time; the `.csproj` references carry no version. For the other templates,
  `cratis new` resolves floating references to the latest release; a failed step is reported in the
  summary and leaves that reference floating.

## What the cratis template generates

| Path | Contents |
| --- | --- |
| `MyApp.csproj` | Web SDK project. `Cratis` brings Arc, the Chronicle client, Swagger and the proxy generator; `Cratis.Arc.MongoDB` or `Cratis.Arc.EntityFrameworkCore` reads the projected read models |
| `Program.cs` | `AddCratis` and `UseCratis`, the route setting, Swagger, static files and the fallback to `index.html` |
| `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig` | Shared build settings (warnings as errors), central package versions and analyzer rules |
| `SomeModule/SomeFeature/Registration/when_registering` | A specification for `Register`; specs compile into the application in Debug only |
| `appsettings.json` | Chronicle connection and event store, Arc route settings, read-model store |
| `MyAppDbContext.cs` | SQL choices only: a read-only Entity Framework Core context over the projected tables |
| `SomeModule/SomeFeature/Registration` | Command `Register`, event `Registered`, reactor that logs `Registered: <name>` |
| `SomeModule/SomeFeature/Listing` | Read model `Listing` projected from `Registered`, observable query `AllListings` |
| `SomeModule/SomeFeature/SomeId.cs`, `SomeName.cs` | The event source id and a `ConceptAs<string>` value |
| `*.ts` and `index.ts` beside the `.cs` files | Generated TypeScript proxies the frontend imports |
| `.frontend/` | The frontend shell only: `index.html`, the entry module `main.tsx` (wraps `App` in the Arc and Components providers), `index.css`, `vite.config.ts` and the TypeScript configuration. No screens live here |
| `App.tsx` | The root component: the routes (`/` to `Home`, `/demo` to the sample feature) inside the dialog provider. Add a route here for each new page |
| `Home.tsx` | The landing page served at `/`; replace it with the application's own |
| `tsconfig.json` | Only extends `.frontend/tsconfig.json`, which includes every `.ts` and `.tsx` file under the project except `vite.config.ts`, `node_modules/` and `wwwroot/`. Change compiler settings in `.frontend/tsconfig.json` |
| `package.json`, `eslint.config.mjs` | Frontend dependencies, the `dev`, `build` and `lint` scripts, and the lint configuration; `yarn build` type-checks, then writes to `wwwroot/` |
| `docker-compose.yml` | Chronicle development image, Aspire dashboard, the database container of the choice |

`Program.cs` with the default MongoDB choice:

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.AddCratis(
    configureChronicleBuilder: chronicle => chronicle.WithCamelCaseNamingPolicy(),
    configureArcBuilder: arc => arc.WithMongoDB(configureMongoDB: mongo => mongo.WithCamelCaseNamingPolicy()));

// Paired with CratisProxiesSegmentsToSkip in MyApp.csproj.
builder.Services.PostConfigure<ArcOptions>(o => o.GeneratedApis.SegmentsToSkipForRoute = "MyApp".Split('.').Length);
builder.Services.AddControllers();
builder.Services.AddMvc();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options => options.AddConcepts());

var app = builder.Build();
app.UseRouting();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseWebSockets();
app.MapControllers();
app.UseCratis();
app.UseSwagger();
app.UseSwaggerUI();
app.MapFallbackToFile("/index.html");
await app.RunAsync();
```

`AddCratis` registers Arc, the Chronicle client and identity in one call, and `UseCratis` activates them.
Keep `UseWebSockets`: Arc does not add it, and observable queries stream to the frontend over
WebSockets. The client connects to the Chronicle container; nothing runs an event store inside the
backend. The event store, and the MongoDB database, is named after the project with dots, spaces and
other characters a store name cannot hold removed (`My.App` becomes `MyApp`).

Routes come from namespaces. These settings must stay in step, or the generated proxies call routes
the backend does not serve:

| Setting | Where | Effect |
| --- | --- | --- |
| `CratisProxiesSegmentsToSkip` | `.csproj`, derived from `RootNamespace` | Proxies drop the root namespace from routes |
| `GeneratedApis.SegmentsToSkipForRoute` | `Program.cs`, the project name's segment count | The backend drops the same segments |
| `CratisProxiesSkipCommandNameInRoute` = `true` | `.csproj` | Proxies omit the command name |
| `Cratis:Arc:GeneratedApis:IncludeCommandNameInRoute` = `false` | `appsettings.json` | The backend omits it too |
| `Cratis:Arc:GeneratedApis:RoutePrefix` = `api` | `appsettings.json` | Every command and query route starts with `/api` |

So `MyApp.SomeModule.SomeFeature.Registration.Register` is served at
`/api/some-module/some-feature/registration`, and the query `AllListings` at
`/api/some-module/some-feature/listing/all-listings`. Other project settings:
`CratisProxiesOutputPath` (the project folder), `CratisProxiesUseSourceFileAsOutputFile` (`Registration.cs`
produces `Registration.ts`) and `CratisProxiesSkipOutputDeletion` (see Gotchas).

Where screens, composition pages and shared components go as the frontend grows is in
`cratis-arc-react-bind-slice`, `references/typescript-structure.md`.

`CratisReadProtection` is `On` in the scaffold. Supported decision reads, such as Chronicle read-model
parameters in a command handler, are read fresh and can guard the append: if an intervening event
matches the guard, the append is rejected and the command writes nothing. `Measure` records without
enforcing, `Off` leaves those parameters unguarded, and any other value fails the build.

## Scaffolding with dotnet new

`cratis new` is the default. Use the .NET template engine only when the Cratis CLI cannot be installed;
it instantiates the same templates, with the same short names:

```sh
dotnet new install Cratis.Templates
dotnet new cratis -n MyApp -o MyApp --allow-scripts yes
cd MyApp
```

What differs from `cratis new`:

- **No `--language` for C#.** C# is the default language of every template.
- **The database is a template parameter with exact names:** `--Database MongoDB`, `PostgreSQL`,
  `MsSql` or `SQLite`. `dotnet new <template> --help` lists that template's parameters.
- **The `cratis` frontend install asks first.** `dotnet new cratis` prompts before running the install
  step. In a script or an agent session always pass `--allow-scripts yes` (run it) or
  `--allow-scripts no` (skip it, then run `yarn install` yourself). With `no`, `dotnet new` can report
  a non-zero exit code for the skipped step although the project was created; check the output and
  the created files. Pass the option to `cratis` only: the other templates run no script, and
  `cratis-aspire` rejects it.
- **No AI content is installed.** The scaffold contains `.cratis/ai.json`, but nothing is synced.
  Once the Cratis CLI is available, run `cratis ai update` in `MyApp` and commit the result.
- **Template updates** come from `dotnet new update`, not `cratis update`.

For `cratis-aspire`, the NuGet references are added by `dotnet new` itself, and those steps continue on
error. Do not assume the result equals what `cratis new` writes: read the output, then open every
generated `.csproj`. Check the Cratis `PackageReference` entries that are active for the chosen database: each
must carry a release version. Where one still says `*`, set the version in place and keep the
`Condition` on its `ItemGroup`; a reference under a condition for a database you did not choose is
inactive and can keep `*`. Add a reference that is really missing with
`dotnet add <path to the owning .csproj> package <id>`: `cratis-aspire` has no project file at the
solution root. Everything else in this reference applies unchanged.

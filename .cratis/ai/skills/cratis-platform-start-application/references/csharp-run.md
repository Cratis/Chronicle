<!-- cratis-ai-managed: skills/cratis-platform-start-application/references/csharp-run.md -->
# Run and smoke-check a new application in C#


## Run

From `MyApp`, after Chronicle reports `Healthy`:

```sh
yarn install
dotnet build
dotnet run
```

- `yarn install` is needed when the summary reported the install as declined.
- Every build regenerates the proxies, so build after changing a command or query and before starting
  Vite. `dotnet run` builds first.
- The backend listens on `http://localhost:5000`; Swagger is at `http://localhost:5000/swagger`.
- `yarn dev` in a second terminal serves `http://localhost:9000` and forwards `/api`, `/.cratis` and
  `/swagger` to `http://localhost:5000`. If the backend listens elsewhere, for example through `--urls`
  or `ASPNETCORE_URLS`, change the proxy targets in `.frontend/vite.config.ts`.
- Without Vite: `yarn build` writes the frontend to `wwwroot/`, and the backend serves it on
  `http://localhost:5000`. The scaffold's build is not minified (`build.minify` is `false` in
  `.frontend/vite.config.ts`); turn minification on there before shipping a production build.

## Smoke check

In the browser: open `http://localhost:9000`, choose **Demo**, **Register** a disposable name, and see it
in the list; the backend logs `Registered: <name>`.

Without a browser, with the backend running:

```sh
curl -s -X POST http://localhost:5000/api/some-module/some-feature/registration \
  -H 'Content-Type: application/json' -d '{"name":"Smoke test"}'
curl -s http://localhost:5000/api/some-module/some-feature/listing/all-listings
```

The command returns a command result with `"isSuccess":true`. A plain `GET` of the observable query
returns its current result once, with the read models in `data`. Projection is eventually consistent:
if the name is missing, repeat the query. A failed command lists the cause in `validationResults` or
`exceptionMessages`.

## Databases

| Choice | Read-model package | `AddCratis` configuration | Read models live in |
| --- | --- | --- | --- |
| `mongodb` | `Cratis.Arc.MongoDB` | `WithMongoDB` and the camel-case naming policy on both Chronicle and MongoDB | Database `MyApp` on `Cratis:MongoDB:Server` (`mongodb://localhost:27017`) |
| `postgresql`, `mssql` | `Cratis.Arc.EntityFrameworkCore` | `WithEntityFrameworkCore` with `ConnectionStrings:Cratis`; no camel-case policy | Database `chronicle+MyApp` in the `database` container |
| `sqlite` | `Cratis.Arc.EntityFrameworkCore` | As above | File `chronicle-data/chronicle+MyApp.db` in the project folder |

With the SQL choices, `Cratis:Chronicle:DefaultSinkTypeId` is `SQL`, so Chronicle projects read models
into tables named after the pluralized read-model type, with a column per property. The backend reads
them through `MyAppDbContext`, which derives from `ReadOnlyDbContext`; Arc discovers and registers it, so
there is no `AddDbContext` call. Each new read model needs a `DbSet` and its table mapping there:

```csharp
public class MyAppDbContext(DbContextOptions<MyAppDbContext> options) : ReadOnlyDbContext(options)
{
    public DbSet<Listing> Listings => Set<Listing>();
    public DbSet<OpenTicket> OpenTickets => Set<OpenTicket>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Listing>().ToTable("Listings");
        modelBuilder.Entity<OpenTicket>().ToTable("OpenTickets");
    }
}
```

A query then returns `dbContext.OpenTickets.Observe()`; with MongoDB it takes
`IMongoCollection<OpenTicket>` and returns `collection.Observe()`, with no extra registration.

## Gotchas

- **The scaffold has no launch profile.** Without `Properties/launchSettings.json`, `dotnet run` listens
  on ASP.NET Core's default `http://localhost:5000`, which is what the Vite proxy targets. A launch
  profile added later, by hand or by an IDE, takes over the listening address: set its
  `applicationUrl` to `http://localhost:5000` or change the proxy targets in
  `.frontend/vite.config.ts` to match. The scaffold needs neither a launch profile nor user secrets
  to run locally.
- **Keep `CratisProxiesSkipOutputDeletion` set to `true`.** The proxy output folder is the project
  folder, and without this setting the generator deletes its output folder before writing.
- Never edit the generated `.ts` and `index.ts` proxies; each build overwrites them.
- Change `RootNamespace` and the project name in `Program.cs`'s segment count together; see the route
  table above.
- The Chronicle connection string in `appsettings.json` uses the development client of the development
  image. Use `cratis-platform-configure-environment` (where installed) for any shared or production environment.
- The SQLite connection string is a relative path; run the backend from the project folder.
- `chronicle-data/` and `wwwroot/` are ignored by Git; do not commit them.

---
name: cratis-platform-start-application
description: Use when choosing a Cratis application template and database, scaffolding with cratis new or dotnet new, and running it locally for the first time. Not for Stage rendering (`cratis-stage-render-slice`), hosting Arc without a template (`cratis-arc-host-application`), multi-service orchestration, or configuring storage or Chronicle in an existing host. The named skills apply where installed.
---
<!-- cratis-ai-managed: skills/cratis-platform-start-application/SKILL.md -->

# Start a new Cratis application from a template

## Contents

- When to use
- How scaffolding works
- Default path
- When a step fails
- Capability catalog
- Done and next

## When to use

Use this skill to create an application you will implement by hand, including when an accepted
Screenplay model supplies the design: keep the `.play` files and scaffold into a new application
directory.

- **Stage will render the app:** do not run `cratis new`; the first render scaffolds it. See `cratis-stage-render-slice` (where installed).
- **No agreed design:** `cratis-platform-build-application` (where installed) routes from business understanding to code.
- **No backend template:** see Not supported in this SDK in your language reference, then wire the host with `cratis-arc-host-application` (where installed).
- **Existing host reads the wrong Chronicle data:** use `cratis-platform-configure-environment` (where installed).
- **Cratis CLI unavailable:** use `Cratis.Templates` with `dotnet new` for C#. It writes `.cratis/ai.json` but installs no AI content. See Scaffolding with dotnet new in `references/csharp-template.md`.

Python has no reference here: use Arc for Python and its Chronicle client (`cratis-arc-select-backend-sdk` where installed), apply these steps and name any gap.

`MyApp` is an illustrative name; use the application's own. `SomeModule`, `SomeFeature`, `Registration`
and `Listing` are the template's sample names.

## How scaffolding works

`cratis new` is the Cratis CLI's own template engine. It reads `dotnet new` template packages but does
not need `dotnet new` to run.

- **Template set.** The first run downloads the Cratis template set from the NuGet feeds configured for
  the current directory into `~/.cratis/templates`; later runs use that set without touching the
  network. `cratis update` refreshes it together with the CLI, and `--version` uses another template
  version for one run without replacing the installed set.
- **The language selects the package.** `--language` picks the template package and its language
  variant, and is required whenever a template is instantiated. Without a template name, `cratis` is used.
- **The name drives the output.** `-n MyApp` replaces the template's sample name in file names and
  contents, creates `./MyApp` unless `-o` names another directory, and becomes the Chronicle event store
  name with `/ \ . " $ * < > : | ?` and spaces removed.
- **Post-creation steps run after the files are written.** .NET templates restore packages (all
  but `cratis` add references first); restore runs only when `dotnet` is on `PATH` and is otherwise
  reported as not performed. Gradle templates mark their scripts executable. The frontend dependency install runs
  an external program, so it is a *script*: declined unless `--allow-scripts yes`. Every Cratis template
  step continues on error, so the exit code stays `0` when one is declined or fails; read the summary
  and do skipped steps yourself.
- **AI content is synced on creation.** Every template writes `.cratis/ai.json` selecting its Cratis AI
  profile, its languages and all six harnesses (claude, codex, copilot, cursor, opencode, pi), and the
  CLI then syncs that content into the new project exactly as `cratis ai update` would. A failed sync is
  reported and never discards the scaffold.
- **Agent sessions are non-interactive.** When input or output is redirected, `--no-prompts` is given,
  or the CLI detects an AI agent session, nothing prompts: parameters take their defaults, a bare
  `cratis new` (the wizard) refuses to start, and `--allow-scripts prompt` fails. Always pass
  `--language` and `-n` for creation, even when naming the template.
- **Local runtime.** The `cratis` and Chronicle-only templates ship a Docker Compose file running the
  Chronicle development image and an Aspire dashboard, with every port bound to loopback. The C#-only
  `cratis-aspire` template starts them from its app host instead. The generated host
  connects with Chronicle's well-known development client credentials, so this setup is for a trusted
  local machine only.

## Default path

This path uses the `cratis` template. Run the commands from the parent of the new application
directory, with Docker and its Compose plugin running and access to the package feeds. For the other
templates, see Templates below and your language reference.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

Before the project exists, use the reference for the backend you intend to build.

1. **Choose the language.** Use the backend language the team will maintain. When nothing decides it,
   use `csharp`, the only language that offers every template. Install what Prerequisites in your
   language reference lists, and run `corepack enable` once so `yarn` uses the release the generated
   `package.json` declares.
2. **Scaffold.**

   ```sh
   cratis new --language <language> -n MyApp
   cd MyApp
   ```

   Done when the exit code is `0` and the summary lists the created files. Expect the frontend install
   to be reported as declined.
3. **Check the AI content.** Run `cratis ai status`; it should show the template's profile (see
   Templates below) and its languages. If the summary reported the sync as skipped or failed, run
   `cratis ai update` in `MyApp`, and diagnose the error it reports before retrying.
4. **Start Chronicle.** Run `docker compose up -d`, then `curl --insecure https://localhost:35000/health`
   until it prints `Healthy`; `--insecure` is only for this local endpoint's self-signed development
   certificate. If it never does, see When a step fails.
5. **Install, build and start the backend.** Follow Run in your language reference: install the
   frontend dependencies, build (the build generates the TypeScript proxies the frontend imports), then
   start the backend in its own terminal (TypeScript: `yarn dev` runs both; skip step 6).
   Done when the backend reports that it is listening.
6. **Start the frontend.** In a second terminal in `MyApp`, run `yarn dev`. Vite serves
   `http://localhost:9000` and forwards `/api` and `/.cratis` to the backend.
7. **Smoke check.** Open `http://localhost:9000`, choose **Demo**, register a disposable name, and see
   it appear in the list. For a check without a browser, see Smoke check in your language reference.
8. **Stop.** Press Ctrl+C in both terminals, then run `docker compose stop`, which keeps the containers
   and their data. `docker compose down` removes the containers and, except with SQLite, every event
   and read model, so use it only to start over.
9. **Commit.** Commit the scaffold with its frontend lockfile, `.cratis/ai.json`,
   `.cratis/ai.manifest.json` and `.cratis/ai`, so everyone gets the same dependencies and guidance.

The demo is a smoke check, not the domain design. Copy its layout for real slices: module, feature, then
behavior (`SomeModule/SomeFeature/Registration`), with no `Features/` wrapper.

## When a step fails

- **Exit `5`:** an option value is invalid, options conflict, or a named template lacks `--language`.
  The message names the option.
- **Exit `2` with "needs a template":** the wizard cannot run non-interactively. Pass `--language`
  and `-n`.
- **Exit `2` with "is not empty":** the output directory already has files. Choose a new directory;
  use `--force` only to scaffold over files deliberately.
- **Exit `2` for an unknown template or parameter:** list templates with `cratis new list` and a
  template's own parameters with `--parameters`.
- **Exit `2` acquiring the template package:** check access to the NuGet feeds. An installed set under
  `~/.cratis/templates` is reused offline.
- **Chronicle never reports `Healthy`:** read `docker compose ps` and `docker compose logs chronicle`.
  Look for another process holding 35000, 27017, 18888, 4317, 11111 or 30000. Do not run
  `docker compose down` to diagnose; it discards the local data.
- **The frontend cannot resolve its API imports:** the proxies come from the backend build; build the
  backend before starting Vite.
- **The page loads but commands or queries fail:** the backend is not running, or listens on another
  address than Vite's proxy targets; align them (see Run in your language reference).
- **The backend cannot reach Chronicle:** confirm the health check, then use
  `cratis-platform-configure-environment` (where installed).
- **A local run breaks without a code change:** applies to the templates that generate a
  `docker-compose.yml`. It uses the floating `cratis/chronicle:latest-development` tag and pulls it on
  every `docker compose up`, so the local kernel moves forward independently of the Chronicle client
  the application builds with. Read the kernel's version with
  `cratis version --server chronicle://localhost:35000` while the active CLI context is the local
  one. An explicit `--server` that is not the active context's server is sent without that context's
  credentials, so with a remote context active a healthy local kernel can look unavailable; switch to
  a local context or put the local credentials in the connection string. Without `--server` the CLI
  uses `CHRONICLE_CONNECTION_STRING` when set, otherwise the active context, either of which can be
  a remote server. It prints no server version when it cannot connect. A different number is not
  proof by itself: only the .NET client shares the kernel's version, the Kotlin and Java clients are
  versioned on their own. Confirm with the backend's connection error and the release notes. Then
  move the application's Cratis packages forward with `cratis-platform-upgrade-application` (where installed). Do not
  just swap in an older tag: a kernel migrates its storage at startup and never downgrades it, so an
  older kernel needs fresh local storage (disposable data only) or a backup taken before the newer
  kernel ran. A team that needs identical local kernels sets a fixed
  `cratis/chronicle:<version>-development` tag
  from the start and raises it together with the packages.

## Capability catalog

### Templates

| Template | Languages | Creates | Choose when |
| --- | --- | --- | --- |
| `cratis` | csharp, kotlin, java, typescript | Arc and Chronicle backend, React and Vite frontend over generated proxies, the sample slices, Compose file | Default for every new application |
| `cratis-aspire` | csharp | The same application plus an Aspire app host project and a shared infrastructure project for telemetry, resilience and service discovery | A .NET team wants Aspire to start Chronicle, the database and the backend and show their telemetry |
| `cratis-chronicle-console` | csharp | A console program that appends a sample event and reacts to it | Chronicle without Arc or a frontend, for a worker or a tool |
| `cratis-chronicle-web` | csharp | A minimal web host whose sample endpoints append an event and return projected read models | Chronicle behind your own HTTP endpoints, without Arc or a frontend |

`cratis-aspire`, `cratis-chronicle-console` and `cratis-chronicle-web` are C#-only; your language
reference states the alternative. Each template's `.cratis/ai.json` selects one AI profile:
`cratis/application/<language>` for `cratis` (csharp, kotlin, java, typescript) and `cratis-aspire`, with languages `<backend>,typescript`; `cratis/application/chronicle-dotnet`
with language `csharp` for both Chronicle-only templates.

### Command options

| Option | What it does | Use when |
| --- | --- | --- |
| `[TEMPLATE]` | Template short name; defaults to `cratis` | Another template is needed |
| `list` | Lists short name, name, languages and databases of each template | Discovering what the installed set offers |
| `list --all` | Accepted; no effect | Omit it |
| `--language <csharp\|kotlin\|java\|typescript>` | Selects the package and variant; case-insensitive, `c#` accepted; `typescript` needs a current template set (`cratis update`) | Always, when instantiating |
| `-n`, `--name <NAME>` | Project name, output directory and event store name | Always; without it the `-o` directory's name, else the current directory's name, is used |
| `-o`, `--output <PATH>` | Output directory | The application must not land in `./<NAME>` |
| `--database <NAME>` | `mongodb`, `postgresql`, `mssql` or `sqlite`, case-insensitive | Chronicle must store in something other than MongoDB |
| `--allow-scripts <POLICY>` | `no` (default) declines script steps, `yes` runs them, `prompt` asks in a terminal | `yes` when the CLI should install the frontend dependencies |
| `--parameters` | Lists template parameters, choices and defaults without creating a project; pass `--language` to select the variant | Before passing a template parameter |
| `--dry-run` | Reports what would be created; writes no project files and skips post-creation steps and AI sync, but can update the template cache | Previewing the output |
| `--force` | Writes into a non-empty output directory | Deliberately scaffolding over existing files |
| `--no-prompts` | Never prompts; uses given values and defaults | Scripting in a terminal |
| `--format <table\|plain\|json>` | Output format of the summary; on this command `-o` is the output directory | A script parses the result |
| `--version <VERSION>` | Selects a template version for one run; `*` prefers the newest cached stable package if one exists | Deliberately selecting a different template package; use `cratis update` to refresh the installed set |
| `--package <ID>` | Instantiates from another template package | A template outside the Cratis catalogue |
| `--template-path <PATH>` | Instantiates from a local package folder or `.nupkg`; not combinable with `--package` | Testing an unpublished template |
| `--baseline <NAME>` | Applies a template-defined set of alternate defaults | Only for a package that defines baselines; Cratis templates define none |
| `-h`, `--help` | Shows command usage | Checking CLI options rather than template parameters |
| `cratis new` alone | Interactive wizard asking for template, language and database | A person in a terminal; never in an agent session |

### Template parameters

Pass them as `--<Name> <value>` or `--<Name>=<value>`. Names are case-insensitive; choice values are
exact-case. An unknown parameter or choice fails and names the valid ones.

- `--packageManager yarn|pnpm|npm|none` (default `yarn`): the `cratis` template's frontend package
  manager, used by its install step and getting-started text. With `pnpm` or `npm`, substitute that
  tool's install and dev commands; `none` skips the template's frontend install step. For Aspire's
  frontend setup, see Aspire in your language reference.
- `--Framework`: the C# templates' target framework; it offers only its default.
- Every Cratis template's `Database` parameter is set through `--database`; long options match
  case-insensitively, so `--Database` is the same option.
- `SkipAiUpdateInstructions` is set by `cratis new` itself, because it runs the AI sync; do not pass it.

### Databases

| `--database` | Chronicle storage in the Compose file | Data lifetime |
| --- | --- | --- |
| `mongodb` | MongoDB bundled in the Chronicle container, published on 27017 | Removed with the Chronicle container |
| `postgresql` | Adds a `database` PostgreSQL container on 5432 with development credentials; Chronicle waits until it is healthy | Removed with the `database` container |
| `mssql` | Adds a `database` SQL Server container on 1433 with development credentials; Chronicle waits until it is healthy | Removed with the `database` container |
| `sqlite` | Chronicle writes database files to a mounted volume | Survives `docker compose down` |

Read models are projected by Chronicle into the same store, and the client's default read-model sink
switches from MongoDB to SQL for the SQL choices. How the backend reads them differs per language; see
Databases in your language reference.

### Template set and versions

- `~/.cratis/templates`: the installed template set every run uses; downloaded on first use.
- `cratis update`: updates the CLI, then installs a newer template set when one exists that this CLI
  supports; `--no-templates` skips the templates. A failed download keeps the installed set.
- Template sets are released separately from the CLI.

### Exit codes

| Code | Meaning |
| --- | --- |
| `0` | Created, listed or described. Declined, skipped and failed continue-on-error steps show only in the summary |
| `1` | A post-creation step that may not fail did fail; no Cratis template step is such a step |
| `2` | The command could not run: unknown template, parameter or choice, a database the template does not offer, template download failure, non-empty output directory, wizard or `--allow-scripts prompt` without a terminal |
| `5` | An invalid or conflicting option value, or `--language` missing |

### Local services

These are the Compose scaffold addresses. For Aspire, see Aspire in your language reference.

| Service | Address | Notes |
| --- | --- | --- |
| Chronicle (gRPC, API, Workbench) | `https://localhost:35000` | Self-signed development certificate; `/health` prints `Healthy` when ready |
| MongoDB | `localhost:27017` | With the `mongodb` choice |
| Aspire dashboard | `http://localhost:18888` | Anonymous access; receives telemetry on 4317 |
| Chronicle cluster ports | 11111, 30000 | Published; only matter for port conflicts |
| Backend | See Run in your language reference | |
| Vite dev server | `http://localhost:9000` | Forwards `/api` and `/.cratis` to the backend |

The backend connects with `Cratis:Chronicle:ConnectionString` in `appsettings.json`: `chronicle://localhost:35000` with the public development credentials `chronicle-dev-client` / `chronicle-dev-secret`. `Cratis:Chronicle:EventStore` names the event store. Read models live in MongoDB database `Cratis:MongoDB:Database` (same name), or with PostgreSQL, SQL Server or SQLite in `ConnectionStrings:Cratis`.

Without a browser, `POST /api/<module>/<feature>` a command (expect `"isSuccess":true`), then `GET /api/<module>/<feature>/<query-name>`; the row shows in `data` after a lag. Worked calls: `csharp-application-route.md` of `cratis-platform-deliver-slice`.

The Kotlin and Java scaffolds also include a one-terminal run script; see Run in your language
reference for what it does on exit.

### AI content

| Command | Use when |
| --- | --- |
| `cratis ai status` | Confirming the selected profiles, harnesses and languages; exits non-zero when a Cratis-managed file was edited locally |
| `cratis ai update` | The creation sync was skipped or failed, or newer guidance is wanted; reuses `.cratis/ai.json` |
| `cratis ai install --profiles <profile> --harnesses <harness> --languages <languages>` | Changing the recorded selection, for example to install only your harness |
| `cratis ai profiles list --all` | Finding scaffold profiles before changing the selection; the default table shows only featured profiles when any are featured |

`cratis ai update` leaves files you edited alone and reports them; resolve those conflicts rather than
overwriting local edits.

## Done and next

Done when `cratis new` exited `0`, the selected template passes its readiness and smoke checks,
`cratis ai status` shows the template's profile, and the scaffold is committed. For `cratis`, use the
checks in Default path; for the other templates, follow Aspire or Chronicle only in your language
reference. Do not require a frontend check for a Chronicle-only scaffold.

Before the first feature, follow `cratis-platform-build-application` (where installed). Discover the business timeline with
someone who can decide what happens (`cratis-modeling-discover-timeline` where installed, in `cratis/screenplay`),
then deliver the first slice with `cratis-platform-deliver-slice`.

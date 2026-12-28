<!-- cratis-ai-managed: skills/cratis-modeling-trace-existing-behavior/references/recovery-inputs.md -->
# Recover a draft without trusting the tool's guesses

## Contents

- Recover from source
- Approve a runtime capture
- Prologue settings
- Preflight before interpreting
- Interpret and hand off

## Recover from source

Use a trusted checkout. `cratis screenplay generate` evaluates the project; analyzing a project is not the same as reading text. MSBuild evaluates the project and may write intermediate build files. Review the project, target imports, destination and intended provider first. Do not run an unfamiliar project's build graph to investigate it. For a trusted project at `src/Helpdesk/Helpdesk.csproj`, an example invocation is `cratis screenplay generate src/Helpdesk/Helpdesk.csproj --file recovered/Helpdesk.play` with approval to create that file. Detection covers Arc, Marten and Marten with Wolverine; resolve competing matches with the owner. An explicit `--provider` is not an isolation boundary for the adapters inside the selected provider.

For Marten and Critter Stack, add `--report-file <PATH>` to keep the JSON generation report, which links each fact to its declaration or loss. Asking for it can add `GEN` omission warnings; read them as gaps in the draft. It overwrites an existing report and needs a different path from `--file`. To read the report instead, pass `--report` with `--file`; it prints text, or JSON with `-o json`. Its format is a preview that can change. An Arc source has no report.

Know what the run could not see before reading its silence as coverage:

- **Selection.** A solution or filter covers its listed projects; a `.csproj` covers that project and its transitive project references only. Projects whose last name segment is `Specs`, `Specifications`, `Tests`, `Test`, `IntegrationTests` or `Specs.AppHost` are always left out, so behavior pinned only by specifications never reaches the draft.
- **Provider.** The provider recognizes the framework declarations it knows. It does not translate arbitrary handler logic, hand-written persistence or code outside the selection, and it reports nothing about what it never looked at.
- **Diagnostics.** Sort them before recording anything. Diagnostics coded `CLI…` describe the run: a missing or ambiguous target, an unrestored or non-compiling project, a framework or provider choice, or an option the provider ignored (`CLI0014`). They are blockers or configuration warnings, not modeling losses. The provider's own diagnostics name a construct it left out or stated more weakly than the code; record each of those as **not expressible**, with the original evidence and how the draft differs.
- **Run diagnostics to act on.** Restore and rerun for an unrestored project (`CLI0005`). Fix the build first when source does not compile (`CLI0008`) or a project yields no compilation and is left out (`CLI0004`); `CLI0003` is an MSBuild load problem. Pass a matching `--framework` for a multi-targeted project (`CLI0015`, `CLI0016`), one `.csproj` when the solution has several deployable hosts (`CLI0009`), and `--provider` when unrelated providers match (`CLI0011`) or the requested one is unknown (`CLI0007`). Trace by reading the code when no project can be generated from (`CLI0001`), no provider recognizes the application (`CLI0010`), no project declares anything a model is made of (`CLI0006`), or framework packages are unclassifiable or newer than supported (`CLI0012`, `CLI0013`). `CLI0014` warns that an option the provider cannot apply was ignored. `CLI0017` and `CLI0018` refuse source paths or project metadata that cannot be identified safely.
- **No document.** When generation produced no source, nothing is written, even with `--file`. Validate only a draft that was actually written.

Then reconcile the draft against the code and tests you inspected: every entry point, decision, write and reader found while tracing should appear in the draft or in the loss table. Failure to bind is not permission to drop a rule, and an inferred name is not the vocabulary owner's decision.

**Walking a running system to recover a Screenplay model?** Use `cratis-screenplay-recover-intent` (profile `cratis/screenplay`).

## Approve a runtime capture

Agree the service, tables, interval, data owner, environment and retention before requesting a capture. For production capture or cleanup DDL, propose the exact action and target, then hand it to the authorized operator to review, approve and execute. Apply the `operational-safety` rule first. Prefer synthetic traffic. Keep connection strings out of committed configuration, and avoid recording secrets rather than relying on later redaction.

Capture scope is wider than it looks:

- **SQL Server.** Unless `enableChangeDataCapture` is `false`, the extractor enables Change Data Capture on the database and on the `tables` you list. An empty `tables` list enables it on every user table that has a primary key. Enabling needs `sysadmin` and a running SQL Server Agent. To leave the database untouched, have the DBA enable CDC on the approved tables and set `enableChangeDataCapture` to `false`.
- **PostgreSQL.** There is no table allowlist. Unless a publication and a slot already exist under the configured `publication` and `slot` names, the extractor creates the publication `FOR ALL TABLES` and a logical replication slot. It needs `wal_level = logical` and a role with the `REPLICATION` attribute. Capture only a dedicated, approved database, or have the DBA create a publication limited to the approved tables under a capture-specific name and verify its table list before starting. Never point the configured names at someone else's slot or publication: the extractor reuses whatever exists.
- **HTTP.** Traffic must be routed through the extractor's reverse proxy, which records method, path with query string and status of `POST`, `PUT` and `DELETE` requests, never bodies. The query string can still carry personal data.
- **Telemetry.** Keep `attributeKeys` minimal (route, method, status, database operation). Never allowlist full URLs, SQL text or user attributes.
- **Files.** Keep one capture folder per run. Interpretation reads every `.jsonl` file in the folder and stamps them all with the supplied Prologue ID; it does not filter by that ID, so a reused folder mixes runs.

Nothing in Prologue removes what capture created. Before capture starts, have the DBA record the baseline and write the cleanup they will run after the extractor stops:

- **SQL Server:** record which tables already had CDC and whether the database had it. Afterwards, disable CDC only on the tables capture enabled, and on the database only if it was off before.
- **PostgreSQL:** snapshot existing slots and publications and the `wal_level`. An inactive slot keeps retaining WAL until it is dropped, so check the slot's retained WAL while capture runs and after it stops. Afterwards, drop only the capture-specific slot and publication, confirm the lists match the baseline, and revert `wal_level` only if it was changed for the capture.

## Prologue settings

`cratis prologue start` writes `cratis-prologue.json`; every setting below sits under `prologue` unless named otherwise.

- `prologueId`: the Prologue the captures belong to; shadowing requires it.
- `output.kind`: `Api` (the default) posts to a Receiver at `output.api.endpoint`; `Json` writes rolling files to `output.json.directory`, rolling after `output.json.maxEntriesPerFile` entries. Use `Json` with a dedicated folder for CLI interpretation.
- `correlation.windowMilliseconds`: how long after a command database transactions and telemetry join the same capture (2 seconds unless set). Run one scenario at a time on a quiet system; concurrent work and background jobs fall into the window.
- `sqlServer[]`: `name`, `connectionString`, `enableChangeDataCapture`, `tables`, `pollIntervalMilliseconds`.
- `postgres[]`: `name`, `connectionString`, `slot`, `publication`. Choose capture-specific names.
- `openTelemetry`: `enabled`, `serviceNames` (empty captures every service no named service claims), `attributeKeys`, and `upstream.http` / `upstream.grpc` to forward telemetry unchanged; leave both empty to make the extractor the terminal collector.
- `services`: name each service of a multi-service system with its own `sqlServer`, `postgres`, reverse-proxy `clusters` and `telemetryServiceNames`; observations from different services are never correlated together, and each becomes its own module.
- `shadowing` and `shadowQueueBytes`: mirror chosen commands to a rebuilt system; requires `prologueId` and the `Api` output. Read [side-car migration](side-car-migration.md).
- `reverseProxy` (root): the routes and clusters the HTTP source proxies.
- `llm` (root): optional refinement during interpretation: `enabled`, `kind` (`Ollama`, `OpenAI`, `AzureOpenAI`, `OpenAICompatible`, `Anthropic`), `endpoint`, `accessToken`, `modelId`, `refinementTimeout`.
- `${secret:<name>}`: any string value can name a secret, resolved at start from the `Prologue:Secrets:<name>` setting or a `PROLOGUE_SECRET_<NAME>` environment variable; an unresolved secret fails startup.

## Preflight before interpreting

Check the captures before trusting any interpretation:

- Capture files exist for every enabled source.
- Commands per route match the scenario you ran, and the status-code mix matches the refusals you expected.
- Note the fraction of database transactions correlated to a command. A low fraction points at concurrency, background jobs or a window that is too short.

## Interpret and hand off

Default to local, heuristics-only interpretation. For an approved capture folder named `captures`, `cratis prologue interpret ./captures --no-llm --file recovered/dynamic/System.play` interprets without sending evidence to a model and writes the draft into an existing, otherwise empty folder (interpretation does not create it, and overwrites an existing file). **Choose model refinement only when** local interpretation cannot answer the agreed question and the owner authorizes disclosure. Without `--no-llm`, a local setting or global provider can select it. Before allowing that path, review the effective provider, endpoint, model, exact evidence and destination with the owner. A provider notice is disclosure, not consent. The same applies to the Prologue Workbench's Discover step, which sends source to the AI providers in its agent pools (the Workbench marks a pool that *Leaves network*): turn it off unless the owner approved that disclosure.

Before hand-off, run `cratis screenplay validate recovered/dynamic --executable` on the isolated draft folder; validating a folder compiles every `.play` file beneath it as one application, so a shared folder mixes the draft with other models. Correlated writes suggest a sequence, not an authorization rule or a proven reason for a change. Trace reads and user-visible fields back to screens and query handlers. Mark guesses and take them to the model owner before implementation.

For a later pass, include the loss table from [resuming a trace](resuming-a-trace.md).

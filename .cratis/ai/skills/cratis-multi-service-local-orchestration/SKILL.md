---
name: cratis-multi-service-local-orchestration
description: Use when laying out a repository of several Cratis services or running them together locally with Aspire or Docker Compose (one shared Chronicle kernel, a store and read-model database per service, CLI contexts, one frontend per service), or when a local service reaches the wrong kernel or store. Not for wiring one service's client, running one Screenplay model in a disposable sandbox, or deploying a production kernel.
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-multi-service-local-orchestration/SKILL.md -->

# Run several Cratis services locally

## Contents

- How a local multi-service system works
- Lay out the repository
- Default path: Aspire AppHost
- Other orchestrators
- Per-service settings
- Capability catalog
- Verify the local system
- Route near misses

## How a local multi-service system works

Locally, several Cratis services share **one** Chronicle kernel. The kernel holds one
event store per service; each service is its own process that connects to that kernel
under its own event-store name. Names in this skill are illustrative.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir); only the project's languages are installed.

Python applications use Arc for Python and the Chronicle Python client (`cratis-arc-select-backend-sdk`); this skill has no Python reference, so apply its steps to those APIs and name any gap.

- **One kernel, not one per service.** A consumer's subscription to a producer's
  public events is resolved by the kernel, so the producer's store must live on the
  same kernel. Crossing kernels needs federation, which is off by default and runs on
  its own mutual-TLS port: a production topology, not a local one.
- **MongoDB must be a replica set.** Appends use transactions and observers and
  observable queries use change streams; a standalone server cannot serve either, and
  observable queries then stay empty.
- **Read models land in a database named after the event store** for the default
  namespace (`<store>+<namespace>` for any other namespace). A service that reads read
  models straight from MongoDB points at the kernel's MongoDB server and that database.
- **The development image is local-only.** It bundles a single-node MongoDB replica
  set, generates a self-signed TLS certificate on every start (valid for `localhost`,
  `chronicle`, `127.0.0.1`, `::1`) and accepts the well-known development client
  `chronicle-dev-client` / `chronicle-dev-secret`. Write those credentials into every
  local connection string, because not every SDK falls back to them when a string
  carries none. Keep its ports on the local machine.
- **Clients reconnect on their own.** Restarting the kernel does not require restarting
  services; startup ordering only avoids failed first attempts.

## Lay out the repository

This is the layout Stage renders for several services, so use it for hand-written
repositories too:

```text
<Repo>/
├── <Repo>.slnx              # every service plus Source/Composition
├── docker-compose.yml       # a local kernel for services run outside the AppHost
└── Source/
    ├── Composition/         # Aspire AppHost: starts Chronicle and every service
    ├── Ordering/            # one service: host, slices, settings, frontend
    └── Billing/
```

- One folder per service, each with its own process, event-store name, read-model
  database, host port and frontend. The name `Composition` is reserved for the AppHost.
- A Stage project name can contain dots, but a MongoDB database name cannot. If Stage
  seeds the store setting from a dotted application name, change it explicitly to a short,
  distinct name such as `Ordering`; use that exact store name in contracts and subscription
  configuration. Check the physical database name including any prefix, suffix and namespace.
- Services share nothing but contracts packages: a producer's public events live in its
  own contracts package, marked with the producer's event-store name, and consumers
  depend on that package, never on the producer's service. The `cratis-chronicle-publish-contract`
  skill owns contracts and subscriptions.
- One Screenplay model folder per service, inside that service's folder, never one
  above all services: a folder of `.play` files compiles as one application. Read
  `cratis-screenplay-streams-and-consistency` before modeling across services.
- Done when every service folder builds on its own and none references another
  service's project.

## Default path: Aspire AppHost

Choose this when the repository has a .NET toolchain: any .NET service, or a
Stage-rendered repository (which already contains `Source/Composition`).

1. Add the `Cratis.Chronicle.Aspire` package to the AppHost only; services never
   reference it.
2. Add one Chronicle resource named `chronicle`. In run mode it is the development
   image. Expose its bundled MongoDB as a second endpoint so services can read their
   read models.
3. Add each service with a reference to `chronicle`, two environment variables built
   from the endpoints Aspire assigns, and a wait for `chronicle`:
   `Cratis__Chronicle__ConnectionString` (the `grpc` endpoint, with the development
   credentials) and `Cratis__MongoDB__Server` (the MongoDB endpoint). Variables outrank
   the service's settings files, so the localhost values those files keep for runs
   outside the AppHost stay harmless.
4. Keep each service's event-store name and read-model database name in the service's
   own settings, so it behaves the same inside and outside the AppHost.
5. Give every service its own HTTP address before starting two hosts. If a
   scaffold-generated host still fails because port 11111 or 30000 is taken, that is a
   scaffold issue, not application configuration: see Avoid host-process port
   collisions in your SDK reference.
6. Run the AppHost. Its dependency wait is not a readiness gate without a health check.
   If startup requires a ready kernel, probe `/health/ready` over HTTPS with a certificate
   the AppHost trusts. Verify every service reaches the kernel address Aspire assigned;
   an unexpected `localhost:35000` usually means an override is missing or read from the wrong key.

The AppHost integration is C#-only; see Aspire AppHost in your SDK reference for the
complete setup, including the AppHost project, host-process isolation, frontends as
resources, local sign-in through AuthProxy, readiness, persistence and external storage.

Hosts that read `Cratis` configuration from settings files and double-underscore
variables take these variables as they are; any other service reads them (or names
the AppHost chooses) and passes them to its client, as `cratis-chronicle-connect-application`
shows per SDK.

## Other orchestrators

| Choose | When |
| --- | --- |
| **Kernel-only Compose** (the root `docker-compose.yml`) | Services run individually from the IDE or shell without the AppHost; resolve the same host-process port collisions before starting them together |
| **Full Compose** | Services must run as containers, or the repository has no .NET toolchain |

Read [Docker Compose](references/docker-compose.md) for both configurations. Kernel-only
Compose runs the development image with 35000 and 27017 published, named volumes for
`/data/db` and `/data/configdb` and a health check. Services then use
`chronicle://chronicle-dev-client:chronicle-dev-secret@localhost:35000` and
`mongodb://localhost:27017/?directConnection=true`, so only their store name,
read-model database and host port differ. Bind the published ports to `127.0.0.1` because the image accepts
well-known credentials. Services rendered as separate applications each carry such a
file; run exactly one kernel and point every service at it.

## Per-service settings

| Setting | Local value | Why |
| --- | --- | --- |
| Kernel connection string | `chronicle://chronicle-dev-client:chronicle-dev-secret@<kernel host>:35000`, or the address Aspire assigned | Same kernel for every service, as the development client |
| Event-store name | The service's own name, equal to the store its contracts are marked with | Subscriptions name stores; never leave it to a derived default |
| Read-model server and database | The kernel's MongoDB, database named like the event store | Only for services that read MongoDB directly |
| TLS validation | Use your SDK's development certificate settings only for the local kernel; validate everywhere else | The generated certificate is self-signed and new on every start |
| Host port | Distinct per service and frontend dev server; 35000 and 27017 are the kernel's normal Compose ports | Avoid bind failures and accidental traffic to a different process |

How each SDK reads these values is in `cratis-chronicle-connect-application`.

## Capability catalog

Kernel images and ports

- `cratis/chronicle:latest-development`: kernel with bundled replica set, generated
  certificate and development client; the local default. It starts the bundled MongoDB
  only while `Cratis__Chronicle__Storage__Type` is MongoDB (the default), and points the
  kernel at it only when no storage connection details are supplied.
- An open-file-limit warning from the bundled MongoDB at startup: raise the container's
  `nofile` limit to 65536 (`ulimits` in Compose, `--ulimit` for `docker run`).
- `cratis/chronicle:latest-development-slim`: same without MongoDB; use when the replica
  set runs as its own container.
- `cratis/chronicle:latest`: production image; plan for configured storage, a certificate for TLS listeners and an encryption certificate for internal authentication. See `cratis-chronicle-deploy-kernel` for exceptions.
- Port 35000: client gRPC, Workbench, REST, OAuth and health, over TLS on one port;
  `Cratis:Chronicle:Port` moves it, which every connection string must then follow.
- Ports 11111 and 30000: Orleans silo and gateway; leave unpublished for one node.
- Port 27017 inside the development image: the bundled MongoDB; expose it only to
  services that read read models directly.
- Health routes: `/health/live` (listener up; liveness), `/health` and `/health/ready`
  (readiness).
- `Cratis:Chronicle:Health:Port`: add a dedicated HTTP/1.1 listener when the orchestrator needs a separate probe port.
- `Cratis:Chronicle:Health:Tls`: turn off TLS on a private dedicated probe port only when needed; independent of the main listener.
- `Cratis:Chronicle:Health:Exclusive`: serve only health routes on the dedicated port, keeping the API off it.
- `Cratis__Chronicle__Storage__Type`: choose the external storage provider when not using bundled MongoDB.
- `Cratis__Chronicle__Storage__ConnectionDetails`: point the selected provider at its database.
- `Cratis:Chronicle:Storage:DatabaseNamePrefix`: prefixes every MongoDB database name,
  read-model databases included; a service reading read models directly must use the
  prefixed name.

Aspire hosting (see Aspire AppHost in your SDK reference)

- Chronicle resource: adds one kernel with an assigned host port; run mode uses the development image and publish mode uses the production image.
- MongoDB replica-set resource: use with a slim kernel image when the database must have its own lifecycle.
- Storage configuration: choose MongoDB, PostgreSQL, SQL Server or SQLite only when overriding the development image's bundled storage.
- Certificate and vault configuration: mount TLS and encryption certificates or route compliance keys to HashiCorp Vault or Azure Key Vault when deploying a kernel.
- Resource reference: adds a credential-free named connection string; prefer the explicit service setting for predictable credentials and configuration precedence.
- Endpoint override: use a fixed host port for a stable Workbench or CLI address, or add an endpoint for read models or a readiness probe.
- Volume mount: persist the bundled database across AppHost runs when local state must survive.

Per-service connection (owned by `cratis-chronicle-connect-application`)

- `skipTlsValidation`: accept an untrusted development certificate only for the local kernel.
- `disableTls`: use cleartext only against a kernel deliberately configured that way; do not send OAuth client credentials over cleartext.
- `auth=none`: choose anonymous transport only for a kernel that permits it.
- `apiKey`: supply an access token for a kernel configured for that authentication path; do not combine it with username/password.
- A .NET service with no event-store name derives one from its program identifier or
  entry assembly; set it explicitly in multi-service systems.

`cratis` CLI (owned by `cratis-chronicle-cli-operations`)

- `cratis context create <name> --server <connection string> -e <store> [-n <namespace>]`:
  one context per service store on the shared kernel.
- `cratis context set|list|show|rename|delete|set-value|path`: switch and manage contexts.
- `--server` overrides `CHRONICLE_CONNECTION_STRING`, which overrides the active context's server; use an explicit server when checking a particular run.
- `-e`/`--event-store` and `-n`/`--namespace` override the active store and namespace on commands that select them.
- `cratis chronicle event-stores list`: the initialized stores visible to the caller on the selected kernel, not just the services in this run.
- `cratis chronicle subscriptions list|add|remove`: cross-store subscriptions of the
  selected store.

Frontends

- One frontend per service, served by that service or by a dev server that proxies the
  API route to it; generated Arc proxies call routes relative to the origin.
- `microservice` on the Arc provider: routing metadata sent as the `x-cratis-microservice`
  header or query argument, for an ingress that routes one frontend to several services;
  Arc does not configure the ingress.
- `apiBasePath` on the Arc provider: a prefix for Arc requests when the service sits
  under a path.
- `origin` on the Arc provider: an absolute origin for Arc requests when the frontend is
  served from another origin than its service; the service must then accept
  cross-origin requests.
- Nested Arc providers do not isolate identity or transport configuration; do not rely
  on them for several services in one frontend.
- Types several services share are generated once by mapping their assembly to a
  package with `AssemblyToPackageMapping` (C#-only); `cratis-arc-generate-proxies`
  owns it.

Stage rendering (owned by `cratis-stage-render-slice`)

- `ServiceLayout`: puts service output under `Source/<ProjectName>/` and omits shared files; use for each service, not to move an existing tree.
- `RepositoryRoot`: adds repository CI files for a standalone application; mutually exclusive with `ServiceLayout`.
- `CratisRendering.PlanRepository`: plans the shared build files, solution, AppHost and kernel-only Compose file; no service Dockerfiles.
- Repository planning takes a repository name and at least one service name, each a dot-separated identifier without paths or reserved keywords.
- Names are checked for case-insensitive service duplicates, reserved `Composition`, and Aspire resource collisions (including `chronicle`). Resource names are lowercased and runs of non-alphanumeric characters become hyphens, so `Sales.Api` and `Sales_Api` collide.

## Verify the local system

1. Confirm kernel readiness and that every service connects to the kernel for this
   run. Set `LOCAL_CHRONICLE` to its development connection string, using Aspire's
   assigned host and port or the published Compose address. Pass it explicitly to both checks:

   ```sh
   cratis chronicle event-stores list --server "$LOCAL_CHRONICLE"
   cratis chronicle subscriptions list --server "$LOCAL_CHRONICLE" -e Billing
   ```

2. Check that every expected service store is present for the CLI identity; other initialized stores can
   legitimately be listed. Match each effective store name to its contracts, and
   verify that the consumer lists every expected producer.
3. Perform an action in the producer and verify delivery through to the consumer's
   private event. Restart only the kernel and verify that clients reconnect and forwarding resumes.

If the subscription check shows nothing, check the consumer's contracts reference before the
orchestration; `cratis-platform-verify-service-handoff` owns delivery checks.

## Route near misses

- Contracts and subscriptions: `cratis-chronicle-publish-contract`. Verifying delivery
  between services: `cratis-platform-verify-service-handoff`.
- Kernel storage, TLS, certificates, clustering, federation and production images:
  `cratis-chronicle-deploy-kernel`.
- Bootstrapping one Arc service: `cratis-arc-host-application`; its Chronicle client:
  `cratis-chronicle-connect-application`.
- Rendering a service from its model: `cratis-stage-render-slice`.
- Running one Screenplay file or folder to try a model: `cratis-stage-run-sandbox`.
  `cratis run` boots a disposable Stage sandbox, not the shared multi-service kernel.
- CLI beyond contexts and stores: `cratis-chronicle-cli-operations`.

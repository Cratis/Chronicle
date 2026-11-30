---
name: cratis-multi-service-local-orchestration
description: Use when laying out or locally running several Cratis services with Aspire or Compose, or diagnosing a wrong local kernel or store. Not for deploying the Chronicle kernel to production (use cratis-chronicle-deploy-kernel).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-multi-service-local-orchestration/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Run several Cratis services locally

Locally, a multi-service Cratis system is **one** Chronicle kernel hosting one
event store per service, one MongoDB replica set behind it, every service as its
own process with its own store name, and one frontend per service. Cross-store
forwarding only works inside one kernel, so never start a kernel per service.

## Lay out the repository

```text
Shop/
├── Shop.slnx
├── AppHost/                    # .NET Aspire AppHost (or docker-compose.yml at the root)
├── Ordering/                   # service: ASP.NET host, slices, Ordering.csproj
│   ├── Ordering.Contracts/     # public events only, references Cratis.Chronicle
│   ├── Screenplay/             # this service's model folder, when modeled
│   └── Web/                    # this service's frontend
└── Billing/
    ├── Screenplay/
    └── Web/
```

- One service per folder, each with its own project, `appsettings.json` naming its
  own `Cratis:Chronicle:EventStore`, and its own frontend.
- A `<Service>.Contracts` project per producer, holding public events and the
  assembly-level `[EventStore("<producer store>")]`. A consumer references the
  contracts project (or its package), never the producer's service project.
- One solution may list every project; nothing shares source between services
  except contracts projects.
- One model folder per service (`<Service>/Screenplay/`), never one folder above all
  services: a folder of `.play` files is one application. Read
  `cratis-screenplay-streams-and-consistency` (in `cratis/screenplay`) for multi-service models before modeling.

## Choose the orchestrator

| Default | Use instead when |
| --- | --- |
| **.NET Aspire AppHost** with `Cratis.Chronicle.Aspire` | Docker Compose: the team does not run Aspire, or the services must start as containers |

Both need the same five decisions per service: kernel address, store name,
read-model database, startup order and a health endpoint.

## Default: Aspire AppHost

Add the Chronicle Aspire package to the AppHost. Use one local kernel and one
MongoDB replica set with a distinct event store and read-model database for
each service. Each service references the shared kernel through Aspire.
Read [the Aspire AppHost example](references/aspire.md) for the wiring and for
choosing a slim image, a named resource, or a fixed host port.

## Docker Compose

Order the containers MongoDB → replica-set initiation → Chronicle → services, and
gate each step on health. Chronicle publishes 35000 (clients, Workbench, health over
TLS) to `127.0.0.1` only; its dedicated health port (8080 here, HTTP without TLS)
stays inside the network for the health check; the Orleans ports 11111 and 30000
stay unpublished for a single node. Services reach the kernel at
the `chronicle` service name on port 35000, with the development client id and
secret in the connection string. Read
[references/docker-compose.md](references/docker-compose.md) for the complete file
and the per-service settings.

## A `cratis` CLI context per store

A context stores one server plus a default event store and namespace, so create
one per service on the same kernel:

```bash
cratis context create ordering --server chronicle://localhost:35000 -e Ordering
cratis context create billing --server chronicle://localhost:35000 -e Billing
cratis context set billing
cratis chronicle subscriptions list
```

`-e <store>` on a single command overrides the context. Under Aspire without a
pinned port, use the host port the dashboard shows for the `grpc` endpoint.
`cratis-chronicle-cli-operations` (in `cratis/cli`) owns the rest of the CLI.

## Frontends

- One frontend per service. Its generated Arc proxies call routes relative to the
  origin, so serve each frontend from its own service (static files plus a
  fallback, as the Stage-rendered scaffold does) or from a dev server that proxies
  `/api` to that service. One frontend calling several services needs an ingress
  that routes by the `microservice` metadata; nested `<Arc>` providers do not
  isolate identity.
- Types several services share are generated once: map their assembly to an npm
  package with `<AssemblyToPackageMapping Include="shared" Assembly="Shop.Shared" Package="@shop/shared" />`
  in each service project.
- Ports: give each service and dev server a fixed, distinct port, and keep
  27017 and 35000 for MongoDB and Chronicle. Two Stage-rendered services each ship a
  compose file binding 27017 and 35000; run one kernel from the orchestrator instead
  and point both at it.

## Verify the local system

1. The orchestrator shows MongoDB, Chronicle and every service healthy;
   `cratis chronicle event-stores list` lists exactly one store per service.
2. Each service's effective `Cratis:Chronicle:EventStore` matches its contracts'
   `[EventStore]`, and no service logs a connection to `localhost:35000` it was not
   given.
3. `cratis chronicle subscriptions list -e <consumer>` shows each producer, and an
   action in one service's frontend produces the consumer's private event.
4. Restarting the kernel alone: services reconnect and forwarding resumes without
   restarting them.

## Route near misses

- Contracts and subscriptions: the `cratis-chronicle-publish-contract` skill (in `cratis/chronicle`). Verifying delivery: the `cratis-platform-verify-service-handoff` skill (in `cratis/application/arc-chronicle`).
- Kernel storage, TLS, certificates, clustering and production images: `cratis-chronicle-deploy-kernel`.
- Bootstrapping one Arc service: the `cratis-arc-host-application` skill (in `cratis/arc`); with Chronicle, use the `cratis-chronicle-connect-application` skill (in `cratis/chronicle/client-dotnet`).
- Rendering a service from its model: the `cratis-stage-render-slice` skill (in `cratis/stage`).

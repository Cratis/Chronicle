---
title: REST API internals in Cratis Chronicle
description: The Chronicle REST API client is exposed by the kernel container behind a feature flag, mainly for the Workbench; this covers its internals.
---
The REST API is the HTTP surface the Workbench calls. The Kernel serves it when packaged as a Docker container, and the Workbench can also host it inside a client application. This page explains where the endpoints come from and how to add one.

## Feature flag

`Features.Api` in the Kernel configuration turns the API on or off. It defaults to `true`. Set it with the environment variable `Cratis__Chronicle__Features__Api`. When it is `false`, the Kernel does not register the API services or map its controllers, and the Workbench is not served because it depends on the API (`Features.Workbench` is only honoured when `Features.Api` is on).

## Arc artifacts

The REST endpoints are not a separate API project. The commands and read models the Workbench calls are the Kernel's own Arc artifacts: records in the Kernel `Core` project marked with `[Command]` or `[ReadModel]`. The Arc proxy generator runs when `Core` builds. It produces the gRPC contracts and the TypeScript proxies the Workbench imports, so a contributor does not write controllers or client code by hand.

## Hosting the API

The `Cratis.Chronicle.Workbench` project provides three extension methods:

| Method | Extends | Purpose |
| --- | --- | --- |
| `AddChronicleWorkbenchApi()` | `IServiceCollection` | Adds controllers (camelCase JSON, camelCase string enums), HTTP context access and Swagger generation. |
| `UseChronicleWorkbenchApi()` | `IApplicationBuilder` | Adds Arc, routing, web sockets, controller endpoints and Swagger UI. |
| `UseCratisChronicleWorkbench()` | `WebApplicationBuilder` | Embeds the Workbench in a client application and starts its own web server, which uses the two methods above. |

`UseCratisChronicleWorkbench` takes an optional `Action<ChronicleWorkbenchOptions>` and an optional configuration section. The default section is `Cratis:Chronicle:Workbench`. The Kernel itself calls `AddChronicleWorkbenchApi()` when `Features.Api` is on and maps the controllers in its own pipeline.

## Adding an endpoint

1. Add a command or read model record to the Kernel `Core` project, next to the feature it belongs to (for example `Source/Kernel/Core/Alerts` or `Source/Kernel/Core/Observation`).
2. Mark a command record with `[Command]` and give it a `Handle` method. Mark a read model record with `[ReadModel]` and give it a static query method. Existing artifacts show the pattern and the authorization attributes to apply.
3. Build `Core`. The generator updates the contracts and the proxies under `Source/Workbench/Features`.
4. Commit the generated files with your change.

Write XML documentation comments on the record and its parameters. Swagger includes them in the API description.

## Example call

`AlertIncidentLookup.GetOpenIncident` is exposed as a query at `/api/alerts/get-open-incident`. It requires `eventStore` and `incidentId`, and accepts an optional `namespace`:

```bash
curl "http://<host>:<port>/api/alerts/get-open-incident?eventStore=my-store&incidentId=<guid>"
```

Replace the host and port with the address of your Kernel. When authentication is enabled, the request must carry a valid session.

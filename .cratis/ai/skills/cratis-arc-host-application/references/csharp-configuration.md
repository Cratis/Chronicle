<!-- cratis-ai-managed: skills/cratis-arc-host-application/references/csharp-configuration.md -->
# Configure a C# Arc host

Start with the application's existing configuration. With the default .NET environment provider, replace each `:` with `__`: `Cratis:Arc:GeneratedApis:RoutePrefix` becomes `Cratis__Arc__GeneratedApis__RoutePrefix`. Keep connection secrets outside committed settings.

| Default section | What belongs there |
| --- | --- |
| `Cratis:Arc` | `ArcOptions`: generated routes, introspection, identity, tenancy, commands and queries. `AddCratisArc(configureOptions: ...)` runs after configuration binding and wins for properties it sets. With `AddCratis`, the callback is named `configureArcOptions`. |
| `Cratis:MongoDB` | `Server` and `Database` for the MongoDB integration. |
| `Cratis:EntityFrameworkCore` | `ConnectionString` and `AutoDiscoverDbContexts` (defaults to `true`; discovery also requires a nonempty connection string). |
| `Cratis:Arc:ReadProtection` | Runtime policy. For each key, this section wins over the legacy root `ReadProtection` key. Set these through configuration, not the options callback. `MaximumMode` defaults to `On` (no cap) and can only lower the mode declared at build time with `CratisReadProtection`. `RequireGeneratedMetadata` defaults to `true`. |

`StartupAdmissionCheck` defaults to `Default`. In Measure mode, `MeasureSampleRate` defaults to `0.1`, `MeasureTailTimeout` to `250` ms, `MeasureScanTimeout` to `5000` ms, and `MeasureScanLimit` to `500` events. These keys also belong under `Cratis:Arc:ReadProtection`.

## Host defaults to check

Keys below are relative to `Cratis:Arc`.

| Key | Default |
| --- | --- |
| `ExposeExceptionDetails` | On only in Development. Arc uses `IHostEnvironment` if available; otherwise it checks `ASPNETCORE_ENVIRONMENT`, then `DOTNET_ENVIRONMENT` if the first is empty. Leave it off in production and use correlated server logs. |
| `Introspection:Enabled` and `Introspection:IdentityDiscovery` | Both on. With `Introspection:RequireAuthentication` unset, discovery is anonymous in Development and requires authentication elsewhere. `Introspection:Roles` requires sign-in in every environment. When authentication is required by default but cannot be enforced, the endpoints are not mapped. |
| `TrustForwardedIdentityHeaders` | Off. Only opt in when a trusted ingress authenticates callers, strips their identity headers, replaces them, and cannot be bypassed. |

## Match generated routes to the host

The host keys below are under `Cratis:Arc:GeneratedApis`. MSBuild settings apply when generating proxies; they do not configure the running host.

| Host key (default) | Match to the build setting |
| --- | --- |
| `RoutePrefix` (`api`) | `CratisProxiesApiPrefix` |
| `SegmentsToSkipForRoute` (`0`) | `CratisProxiesSegmentsToSkip` |
| `IncludeCommandNameInRoute` (`true`) | Inverse of `CratisProxiesSkipCommandNameInRoute` |
| `IncludeQueryNameInRoute` (`true`) | Inverse of `CratisProxiesSkipQueryNameInRoute` |

## Start with the symptom

- **Build succeeds but no proxies appear:** for a project with the proxy generator installed, check `CratisProxiesOutputPath` and `CratisProxiesSkip`.
- **Generated requests return 404:** compare the generated route with the running endpoint, including the settings above. If the host has no endpoint at that route, verify endpoint mapping and command or query discovery.
- **Requests go to the wrong path behind a gateway:** in React, use `apiBasePath` for the deployment prefix, not the `/api` already in the proxy route. Match the path the ingress sends to the host.
- **Discovery returns 404 or challenges:** check which introspection endpoints are enabled and what authentication and roles they require. If forwarded callers are anonymous, verify the ingress and identity configuration before changing trust settings.
- **The query-health feed refuses access:** check `QueryHealth:RequireAuthentication` and `QueryHealth:Roles`, not discovery settings.
- **Observable queries disconnect while idle:** compare `Query:KeepAliveInterval` (30 seconds by default) with the proxy timeout.
- **Startup rejects the time zone:** use an IANA ID for `Calendar:TimeZone` (default `UTC`).
- **A setting has no effect:** check the key and configuration provider, then look for an options callback overriding it. For read protection, check the namespaced runtime key and the compiled mode separately.

<!-- cratis-ai-managed: skills/cratis-arc-host-application/references/csharp-deployment.md -->
# Deploy an Arc application (C#)

## Contents

- One deployable
- Build and publish
- Configure the deployed host
- Put the ingress in front
- Verify
- Alternative: a separately hosted frontend
- Anti-patterns

## One deployable

Default: ship the application as one process. The ASP.NET Core host serves the generated command and query endpoints and the built frontend from one origin, so the browser needs no cross-origin setup and the generated proxies call the API with relative URLs.

The host created by the `cratis` template already has this shape: the frontend build writes to the backend's `wwwroot`, and the host serves it with `UseDefaultFiles()`, `UseStaticFiles()` and `MapFallbackToFile("/index.html")`. For the middleware itself see [the C# host reference](csharp.md).

## Build and publish

1. Install the frontend dependencies with the package manager the scaffold chose, from its lockfile. A clean build workspace has none.

   | Package manager | Frozen install |
   | --- | --- |
   | npm | `npm ci` |
   | Yarn | `yarn install --immutable` |
   | pnpm | `pnpm install --frozen-lockfile` |

   These commands fail without a lockfile, and a project scaffolded without the install step has none. Run the manager's plain `install` once on a development machine, commit the lockfile it writes, and use the frozen install in every build after that.
2. Build the backend: `dotnet build --configuration Release`. This regenerates the TypeScript proxies, which the frontend build compiles against.
3. Build the frontend. In the template this is the `build` script in the root `package.json` (`npm run build`, `yarn build` or `pnpm build`); it type-checks and writes to `wwwroot`.
4. Publish the backend: `dotnet publish --configuration Release --output <folder>`. The publish output includes `wwwroot`.
5. Run the published output on an ASP.NET Core runtime image, as a non-root user.

- Keep this order. Without step 2 the frontend compiles against stale or missing proxies after a backend change. `wwwroot` is not committed in the template, so a publish without step 3 produces a host that answers the API but has no frontend.
- Build the image in two stages: an SDK stage that runs steps 1 to 4 (it needs Node.js and the .NET SDK), and a runtime stage that only copies the publish output.
- Pin the base images and the Cratis packages to released versions for anything other people reach. The template references Cratis packages with a floating version; replace it before shipping.

## Configure the deployed host

Supply environment-specific values as environment variables; `:` in a configuration key becomes `__`.

| Value | Key |
| --- | --- |
| Chronicle connection string | `Cratis__Chronicle__ConnectionString` |
| Event store name | `Cratis__Chronicle__EventStore` |
| Read models in MongoDB | `Cratis__MongoDB__Server`, `Cratis__MongoDB__Database` |
| Read models through Entity Framework Core | `ConnectionStrings__Cratis`, when the host reads its connection string from there as the template does |
| Arc options | `Cratis__Arc__...`; see [host configuration](csharp-configuration.md) |

- Take the Chronicle client credentials and database passwords from the platform's secret store. The client and passwords in the template's `appsettings.json` and `docker-compose.yml` are public development values: never deploy them.
- Give each service its own Chronicle client with access to only the event stores it uses. Registering clients on the kernel is in `cratis-chronicle-deploy-kernel`, `references/authentication.md`; connecting the application is in `cratis-chronicle-connect-application`.
- The listening address is ASP.NET Core's, not Arc's: set `ASPNETCORE_HTTP_PORTS` or `ASPNETCORE_URLS` to what the platform expects. The ASP.NET Core runtime images listen on port 8080 by default.
- Decide whether the deployed host serves the API description. The template serves Swagger for every environment; restrict it to Development or protect it. See [API description](csharp-http.md).
- Give the orchestrator separate liveness and readiness endpoints with ASP.NET Core health checks. Readiness runs the checks tagged `ready`. Liveness runs no dependency check: restarting the host does not bring Chronicle back. A `MapHealthChecks` without a predicate runs every check, so set one on both:

  ```csharp
  builder.Services.AddHealthChecks();

  // after builder.Build()
  app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
  app.MapHealthChecks("/health/ready", new HealthCheckOptions
  {
      Predicate = registration => registration.Tags.Contains("ready")
  });
  ```

  - `AddHealthChecks()` is required before the endpoints are mapped. Call it yourself: a host that does not use Chronicle has no other registration, and calling it twice is harmless.
  - Adding the Chronicle client to an ASP.NET Core host registers the Chronicle connection check and tags it `ready`, so readiness covers Chronicle without more code.
  - Nothing else is tagged for you. For every other dependency the host cannot serve without, add a check with the `ready` tag (`.AddCheck<TCheck>("name", tags: ["ready"])`). A host with no `ready` check always reports ready.

## Put the ingress in front

An application with sign-in either validates tokens in the host itself or sits behind an authenticating ingress such as Cratis AuthProxy. Both are in [authentication and identity](csharp-identity.md).

When using Cratis AuthProxy, make it the only public entry: it signs people in and forwards the identity to the host. Configure it with `cratis-authproxy-configure`.

A host that trusts forwarded identity headers must be reachable only through that ingress. Anyone who reaches it directly chooses who they are.

## Verify

After each deployment follow `cratis-platform-verify-service-handoff`.

## Alternative: a separately hosted frontend

Host the frontend apart from the backend only when it needs a CDN or its own release cadence. Keep one origin for the browser by routing both through the ingress: the frontend at the root, and the host's own paths to the host. Those are the API prefix and Arc's endpoints under `/.cratis/`, such as `/.cratis/commands` and `/.cratis/queries`. The observable-query connections live there too (`/.cratis/queries/ws`, `/.cratis/queries/sse` and the paths below it), so the ingress must pass WebSocket and server-sent-event traffic on those paths to the host. Remove the static-file and fallback middleware from the host then.

When Cratis AuthProxy is the ingress, keep the one-deployable shape and declare the service with a backend only. A proxy service that declares both a frontend and a backend sends `/api/...` to the backend and every other path to the frontend. Arc's endpoints under `/.cratis/` then reach the frontend, which cannot answer them: observable queries never connect.

- Do not work around this by sending the whole `/.cratis/` prefix to the host. The proxy serves sign-in, sign-out, token and other paths under that prefix itself, and it answers `/.cratis/me` by asking the host.
- Do not let the frontend's server relay Arc's paths to the host either. That is a second way into a host that trusts forwarded identity headers.
- When the frontend still has to be hosted apart behind AuthProxy, treat it as a design decision to raise, not a configuration step: every request for Arc's own paths must reach the host through the proxy, with the proxy's own paths untouched. Service declarations are in `cratis-authproxy-configure`.

## Anti-patterns

- Do not run the frontend development server in a deployed environment.
- Do not expose the host directly next to the ingress "for debugging" while it trusts forwarded identity.
- Do not bake secrets or environment-specific settings into the image.

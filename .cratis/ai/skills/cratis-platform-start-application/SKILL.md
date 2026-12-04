---
name: cratis-platform-start-application
description: Use when scaffolding a new Cratis application in .NET, Kotlin, or Java. Not for checking an existing host's Chronicle connection (use cratis-platform-configure-environment).
---
<!-- cratis-ai-managed: skills/cratis-platform-start-application/SKILL.md -->

# Scaffold and run a local Cratis application

For checking an existing host's Chronicle connection, use `cratis-platform-configure-environment` (installed with `cratis/application/arc-chronicle`) if available.

Use this code-first path when you will implement the application by hand, including when an accepted Screenplay model supplies the design. Keep the `.play` files and scaffold into a new application directory. If you don't yet have an agreed design, use `cratis-modeling-discover-timeline` and `cratis-modeling-design-event-model` (in `cratis/screenplay`) first. If Stage will generate the application, do not run `cratis new`; the initial render supplies the scaffold. Use the `cratis-stage-render-slice` skill (installed by the `cratis/stage` profile) instead.

## Choose the backend

Run the commands below from the parent of the new application directory with Docker running and access to the package feeds. Compose-based recipes also need the Docker Compose plugin. The examples create a new `Library` directory.

- Default: for .NET, use [C# with React](references/csharp.md). Choose its Aspire variant for app-host orchestration, or a Chronicle-only template when no Arc or React stack is needed.
- Choose this when a Kotlin Spring Boot backend with React is required: use [Kotlin](references/kotlin.md).
- Choose this when a Java Spring Boot backend with React is required: use [Java](references/java.md).

There is no Go, Elixir, Python, or TypeScript-only Cratis application template. For Go, Elixir, or TypeScript, create a service in that stack and use `cratis-arc-host-application` to wire and verify it. If needed, install the skill with `cratis/arc/go`, `cratis/arc/elixir`, or `cratis/arc/server-typescript`, respectively. For Python, follow that skill's TypeScript host route and call the service's authenticated HTTP endpoint from Python.

The `cratis` template defaults to Yarn. When the project uses npm, add `--packageManager npm` and substitute `npm install` and `npm run dev` for the Yarn commands.

All these application templates default to MongoDB. If the project requires another Chronicle store, add `--database postgresql`, `--database mssql`, or `--database sqlite` to the scaffold command. `cratis new` uses the installed template set. Run `cratis update` before scaffolding if that set needs refreshing.

## After creation

1. Read the scaffold summary and work from `Library`. Script post-actions are off by default. Review the generated frontend dependencies and scripts before installing them yourself.
2. The scaffold writes `.cratis/ai.json`, and `cratis new` attempts the same sync as `cratis ai update`. If the sync did not run, run `cratis ai update` in `Library`; if it failed, diagnose the reported error before retrying. Use `cratis ai profiles list` to confirm the recommended profile from the recipe is available. If not, select a compatible CLI and corpus. If the generated selection differs from the recipe or uses the wrong harness, replace the placeholders below with the recipe's values and your harness (for example, `pi`):

   ```sh
   cratis ai install --profiles <profile> --harnesses <harness> --languages <languages>
   ```

   Check `cratis ai status` for the expected selection. Resolve conflicts without overwriting local edits.
3. For a Compose-based recipe, keep the generated port mappings on loopback because the development dashboard allows anonymous access. Run `docker compose up -d`. For this local self-signed endpoint only, `curl --insecure https://localhost:35000/health` should print `Healthy`. If not, check `docker compose ps` and the service logs before starting the app. For the Aspire recipe, let the app host start the containers instead.
4. Start the app using the selected recipe. For the React sample, open Vite's local URL (normally `http://localhost:9000`), choose **Demo → Register**, and enter a disposable name. It should appear in the list. If not, check that Vite reaches the backend and the backend reaches its intended store. Use the generated `SomeModule/SomeFeature/Registration/` slice as the house example: organize by module, feature, then behavior, with no `Features/` wrapper. The separate Library teaching examples that use `Features/` keep that prefix only for their example routes and identities.
5. Stop foreground app processes with Ctrl+C. For Compose, run `docker compose stop` to preserve containers and their data; do not remove them to diagnose a startup failure.

The demo is a smoke check, not the domain design. Before implementing the first real feature, discover the business timeline (`cratis-modeling-discover-timeline` in `cratis/screenplay`) with someone who can decide what should happen.

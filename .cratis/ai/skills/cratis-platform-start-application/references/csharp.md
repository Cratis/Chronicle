<!-- cratis-ai-managed: skills/cratis-platform-start-application/references/csharp.md -->
# C# scaffolds

- [`csharp-template.md`](csharp-template.md) — read when choosing prerequisites, reading what the cratis template generates, or scaffolding with dotnet new.
- [`csharp-run.md`](csharp-run.md) — read when running the application, running the smoke check, choosing databases or reading the gotchas.
- [`csharp-topology.md`](csharp-topology.md) — read when using Aspire, running Chronicle only, or growing beyond one project.

## Not supported in this SDK

- **A one-terminal run script** (the Kotlin and Java scaffolds have one): run Chronicle, the backend and
  Vite as in Run, or use `cratis-aspire`, whose app host starts Chronicle, the database and the backend
  with one command.
- **`--packageManager` on `cratis-aspire`:** install the frontend in the `MyApp` project folder with the package
  manager you use, and use its dev command in place of `yarn dev`.
- **A target framework other than the template's single `Framework` choice:** install the matching .NET
  SDK rather than retargeting the scaffold.

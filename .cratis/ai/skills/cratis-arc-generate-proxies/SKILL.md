---
name: cratis-arc-generate-proxies
description: Use when generating TypeScript clients from Arc server contracts or diagnosing a stale proxy. Not for consuming a generated hook (use cratis-arc-react-bind-slice).
---
<!-- cratis-ai-managed: skills/cratis-arc-generate-proxies/SKILL.md -->

# Generate and verify the contract

Generate from the server that owns the command or query. Use its registration and route settings, not the language of the consuming UI.

- For an ASP.NET Core project, read [C#](references/csharp.md).
- For a TypeScript package, read [TypeScript](references/typescript.md).
- For a Kotlin module, read [Kotlin](references/kotlin.md).
- For a Java module, read [Java](references/java.md).
- For a Mix application, read [Elixir](references/elixir.md).

For a `go.mod` server, read [Go](references/go.md). Use the HTTP contract when the frontend contract has not been verified with the generator. No [Python](references/python.md) Arc application generator is verified; use the owning service contract.

Regenerate after renaming a contract, compile the consumer, and call one real endpoint. A successful build with a wrong route is not a passing check. Verify ignored or disposable output without staging it. For required tracked output, review the relevant generated diff and stage it only within the assignment; stop if the repository policy and brief conflict.

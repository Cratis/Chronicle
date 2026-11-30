---
name: cratis-fundamentals-name-value
description: Use when naming a scalar domain value or distinguishing an entity identity from its primitive representation. Not for deciding which entity owns history (use cratis-modeling-discover-timeline).
---
<!-- cratis-ai-managed: skills/cratis-fundamentals-name-value/SKILL.md -->

# Name and map a native value

Give each business identity its own name. Choose its owner before its representation: copy an issuer-owned key; generate only when your application owns creation.

- For an ASP.NET Core `*.csproj`, read [C#](references/csharp.md).
- For a Node server with `package.json`, read [TypeScript](references/typescript.md).
- For Kotlin (`*.kt`), read [Kotlin](references/kotlin.md).
- For Java (`*.java`), read [Java](references/java.md).
- For Go (`go.mod`), read [Go](references/go.md).

For an Elixir command or event identity in a `mix.exs` project, read [Elixir](references/elixir.md).

For a Python caller, read [Python](references/python.md): there is no released Arc application SDK for Python, so keep the scalar wire contract and validate it at the owning service boundary.

Round-trip through the production wire and storage codecs. Stop if the scalar becomes a wrapper object, loses precision or can no longer hydrate the named value.

---
name: cratis-arc-host-application
description: Use when configuring or starting an Arc application and verifying that its host serves a registered endpoint. Not for connecting a Chronicle kernel (use cratis-chronicle-connect-application).
---
<!-- cratis-ai-managed: skills/cratis-arc-host-application/SKILL.md -->

# Start and verify the registered host

For connecting an application to a Chronicle kernel, use `cratis-chronicle-connect-application` (installed with `cratis/chronicle`) if available.

Start with one finite query or command that needs no external store. Read the recipe for the module that serves requests, not the language of its client:

- For an ASP.NET Core web project, read [C#](references/csharp.md) ([configuration and defaults](references/csharp-configuration.md)).
- For a Node server package, read [TypeScript](references/typescript.md).
- For Spring Boot with Kotlin sources, read [Kotlin](references/kotlin.md).
- For Spring Boot with Java sources, read [Java](references/java.md).
- For a Go service, read [Go](references/go.md).
- For an OTP application, read [Elixir](references/elixir.md).

For a Python caller, read [Python](references/python.md): no released Arc host recipe is verified, so call a supported service over HTTP instead.

Call the registered route with its actual credentials and inputs. Stop when the response contains the expected application value: a listening port alone does not prove registration. If the route is missing, check registration and the configured prefix before changing business logic. This probe does not prove event delivery.

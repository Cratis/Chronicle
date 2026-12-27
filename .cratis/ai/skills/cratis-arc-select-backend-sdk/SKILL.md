---
name: cratis-arc-select-backend-sdk
description: Use when choosing an Arc backend SDK or proving a first command on the service's native host. Not for selecting an event-store client (use cratis-chronicle-select-client).
compatibility: Requires the toolchain for the selected host.
---
<!-- cratis-ai-managed: skills/cratis-arc-select-backend-sdk/SKILL.md -->

# Choose the backend that owns the request

An Arc backend SDK runs application operations inside the service that owns the feature. The host connects a request to a registered handler and supplies its dependencies. A client proxy describes how to call the service; it doesn't host the handler. Similar HTTP results don't make handler declarations, registration or storage semantics portable.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

A missing reference means this install lacks guidance, not necessarily that the language lacks an SDK. Check released packages and documentation. If no backend SDK is released for the service's language, call the owning service over HTTP instead of adapting another language's reference.

## Default path: prove one command

1. Locate the server project that handles the request. Use its language and existing host, not the language of the caller. Names in the examples are illustrative.
2. Follow the project’s language reference to register one command and satisfy its handler dependencies. If the host cannot resolve the command, check registration or generated metadata before debugging the request body.
3. Execute the command through the service pipeline, not by calling its handler directly. Check the success result and the expected reply or effect. Send a request the service must reject; check the rejection and that the requested change did not happen.

## Capability catalog

- **Host selection:** use the owning service's application SDK to run the operation; use `cratis-arc-host-application` when the host itself needs configuring.
- **Open language choice:** only when no service owns the operation yet, compare the candidates on the host framework already in use, whether handlers are discovered at startup, generated at build time or registered explicitly, and the event-store integration each offers; otherwise the existing service decides.
- **Command binding:** use the SDK’s native declaration and registration mechanism to make a handler reachable; retain the actual route when testing an existing endpoint.
- **Pipeline execution:** exercise the registered command with the required identity and dependencies to test the result seen by a caller, including failures.
- **HTTP compatibility:** when calling across processes, test the exposed method, route, payload casing, success value and failure fields over HTTP. For a shared client, repeat on each host; use a separate validation endpoint only if exposed.
- **Persistence boundary:** when durable storage is required, verify the write independently. A typed reply or a passing in-memory test does not establish a durable append; use `cratis-chronicle-select-client` when selecting the event-store client.

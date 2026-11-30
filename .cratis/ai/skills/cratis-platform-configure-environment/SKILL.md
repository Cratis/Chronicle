---
name: cratis-platform-configure-environment
description: Use when an operator needs to verify a deployed host reached the intended Chronicle store and namespace, or map a named Screenplay secret. Not for registering the client (use cratis-chronicle-connect-application).
compatibility: The host example uses ASP.NET Core. The secret inventory uses the Screenplay CLI.
---
<!-- cratis-ai-managed: skills/cratis-platform-configure-environment/SKILL.md -->

# Verify an existing Chronicle environment

Start with an existing host, its expected store and namespace, and an authorized read-only smoke check. Use a fixture seeded only in that environment; for Library preview, use a known author registration.

1. In the preview host's deployment configuration, supply `Cratis__Chronicle__ConnectionString` through its secret provider. Do not place shared endpoints or credentials in the model or in the preview host's checked-in settings.
2. If preview requires an explicit environment binding, reject a missing deployment input before Chronicle registration. This example assumes the deployment uses only the section key, not the named fallback or a client override:

   ```csharp
   if (string.IsNullOrWhiteSpace(builder.Configuration["Cratis:Chronicle:ConnectionString"]))
       throw new System.InvalidOperationException("Missing Chronicle connection string");
   ```

   Without an explicit binding Chronicle can fall back to its development connection. This guard checks the input, not where the client connected. For a single-host binding, parse the input with `ChronicleConnectionString` (namespace `Cratis.Chronicle.Connections`) and compare `ServerAddress.Host` and `.Port` with the allowed pair. Report only a sanitized missing-value, invalid-value, or mismatch outcome; don't log the original value or parser exception.

## Map a named Screenplay secret

Choose this when a Screenplay system setting needs a deployment secret. For example, given a restored mail extension contract with the `apiKey` setting, declare and map the name in the model. Use the extension reference approved by the deployment and commit its restored lock file:

```play
secret MailerApiKey

system Mailer
  extension "ghcr.io/example/library-mail"
  setting apiKey from secret MailerApiKey
```

Run `screenplay environment model --format json`. Look for `secrets.MailerApiKey` marked secret. The output lists paths and secret flags, not values. Bind the named secret in the deployment's secret store.

## Bind an already-running local service

Choose this when an existing Aspire AppHost supplies the `chronicle` reference. Check `builder.Configuration.GetConnectionString("chronicle")` rather than requiring the preview key. The named connection is a fallback: a section binding or explicit client configuration can override it.

## Prove the app reached the intended store and namespace

In a smoke check running in the app with the intended caller or tenant context, resolve `var eventStore = scope.ServiceProvider.GetRequiredService<IEventStore>();` from the app's service scope (`using Cratis.Chronicle;`). Check `eventStore.Name.Value` and `eventStore.Namespace.Value` against the expected values. Read that fixture's registration with `await eventStore.EventLog.GetFromSequenceNumber(EventSequenceNumber.First, fixtureAuthorId)` (`using Cratis.Chronicle.Events;`). Require the known registration, not merely a successful connection. Use the same check for Aspire and preview.

## When it goes off the usual path

- **Aspire supplies a local reference but the app reaches another store:** check for an inherited `Cratis:Chronicle:ConnectionString` or an explicit value in client registration. Remove the override and repeat the fixture read from the app without printing the connection string.

## Avoid

- Don't expect this CLI inventory to list implicit extension settings or the effective Chronicle connection string. It inventories the model, not the host.
- Don't print a connection string when reporting a missing or unreachable service.

## Related skills

- Use `cratis-chronicle-deploy-kernel` (in `cratis/chronicle/core`) when the target service itself must be provisioned. A successful configuration check does not deploy or authorize changes to that service.

```csharp
using Cratis.Chronicle.Secrets;

// A secret of the event store: every namespace of it sees the secret.
await eventStore.Secrets.Set("orders-api-key", apiKey);

// A secret of one namespace, the namespace of the event store the client uses, takes precedence over one of the event store.
await eventStore.Secrets.Set("orders-api-key", tenantApiKey, SecretStoreScope.Namespace);

// A global secret is visible to every event store, so only an administrator can set it.
await eventStore.Secrets.Set("shared-webhook-token", token, SecretStoreScope.Global);

// Only names and scopes come back; there is no way to read a value.
foreach (var secret in await eventStore.Secrets.List())
{
    Console.WriteLine($"{secret.Name} ({secret.Scope})");
}

var removed = await eventStore.Secrets.Remove("orders-api-key", SecretStoreScope.Namespace);
```

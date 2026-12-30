```csharp
// Store the secrets first: registering a service that names a secret that is not stored is refused.
await eventStore.Secrets.Set("orders-api-key", apiKey);
await eventStore.Secrets.Set("orders-client-secret", clientSecret);
await eventStore.Secrets.Set($"customer-{customerId}-token", customerToken);

await eventStore.ExternalServices.Register("OrdersApi", _ => _
    .Http("https://orders.example.com")
    .AllowWrites()
    .HttpPutUpsert("PutOrder", "/orders/{key}", _ => _

        // The header value comes from the stored secret when the request is built.
        .WithSecretHeader("X-Api-Key", "orders-api-key")

        // {key} is the key of the instance, so every order is written with its own customer's token.
        .WithSecretHeader("X-Customer-Token", "customer-{key}-token")

        // A body property takes its value from a secret the same way.
        .WithSecretValue("client_secret", "orders-client-secret"))
    .HttpDeleteRemove("DeleteOrder", "/orders/{key}", _ => _
        .WithoutBody()
        .WithSecretHeader("X-Api-Key", "orders-api-key")));
```

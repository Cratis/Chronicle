```csharp
await eventStore.ExternalServices.Register("CustomersApi", _ => _
    .Http("https://api.example.com")
    .WithBearerToken(token)
    .AllowWrites()
    .HttpUpsert("PutCustomer", HttpMethod.Put, "/customers/{key}")
    .HttpRemove("DeleteCustomer", HttpMethod.Delete, "/customers/{key}", _ => _.WithoutBody())
    .HttpRead("GetCustomer", HttpMethod.Get, "/customers/{key}"));
```

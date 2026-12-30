```csharp
await eventStore.ExternalServices.Register("CustomersApi", _ => _
    .Http("https://api.example.com")
    .WithBearerToken(token)
    .AllowWrites()
    .HttpPutUpsert("PutCustomer", "/customers/{key}")
    .HttpDeleteRemove("DeleteCustomer", "/customers/{key}", _ => _.WithoutBody())
    .HttpGetRead("GetCustomer", "/customers/{key}"));
```

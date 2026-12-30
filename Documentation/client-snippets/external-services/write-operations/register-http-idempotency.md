```csharp
await eventStore.ExternalServices.Register("OrdersApi", _ => _
    .Http("https://orders.example.com")
    .AllowWrites()

    // A POST is not idempotent by its verb; the service honors the Idempotency-Key header, so say so.
    .HttpPostUpsert("CreateOrder", "/orders/{key}", _ => _.Idempotent())

    // A DELETE is idempotent by its verb; this service appends to an audit trail, so it is not.
    .HttpDeleteRemove("CancelOrder", "/orders/{key}", _ => _.NotIdempotent())
    .HttpGetRead("GetOrder", "/orders/{key}"));
```

```csharp
// Info CHR0086: the gRPC write does not state whether it is idempotent.
await eventStore.ExternalServices.Register("Chr0086Customers", _ => _
    .Grpc("https://customers.example.com")
    .AllowWrites()
    .GrpcUpsert("Put", "customers.Customers/Put", keyField: "id")
    .GrpcRead("Get", "customers.Customers/Get", keyField: "id"));
```

```csharp
using Cratis.Chronicle.ExternalServices;

await eventStore.ExternalServices.Register("Chr0086FixCustomers", _ => _
    .Grpc("https://customers.example.com")
    .AllowWrites()
    .GrpcUpsert("Put", "customers.Customers/Put", keyField: "id", ExternalServiceIdempotency.Idempotent)
    .GrpcRead("Get", "customers.Customers/Get", keyField: "id"));
```

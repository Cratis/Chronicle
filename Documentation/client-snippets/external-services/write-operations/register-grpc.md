```csharp
using Cratis.Chronicle.ExternalServices;

await eventStore.ExternalServices.Register("CustomersGrpc", _ => _
    .Grpc("https://customers.example.com")
    .AllowWrites()
    .GrpcUpsert("Put", "customers.Customers/Put", keyField: "id", ExternalServiceIdempotency.Idempotent, bodyField: "customer")
    .GrpcRemove("Delete", "customers.Customers/Delete", keyField: "id", ExternalServiceIdempotency.Idempotent)
    .GrpcRead("Get", "customers.Customers/Get", keyField: "id"));
```

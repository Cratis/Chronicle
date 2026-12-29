```csharp
await eventStore.ExternalServices.Register("CustomersGrpc", _ => _
    .Grpc("https://customers.example.com")
    .AllowWrites()
    .GrpcUpsert("Put", "customers.Customers/Put", keyField: "id", bodyField: "customer")
    .GrpcRemove("Delete", "customers.Customers/Delete", keyField: "id")
    .GrpcRead("Get", "customers.Customers/Get", keyField: "id"));
```

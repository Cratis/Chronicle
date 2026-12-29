```csharp
[ExternalServiceSink("CustomersApi", "PutCustomer", Remove = "DeleteCustomer", Read = "GetCustomer", Replay = ExternalServiceReplay.Allowed)]
public record Customer(string Name, string Email);
```

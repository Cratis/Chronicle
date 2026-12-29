```csharp
[ExternalServiceSink("CustomersApi", "PutCustomer", Read = "GetCustomer", Replay = ExternalServiceReplay.None)]
public record Customer(string Name, string Email);
```

```csharp
using Cratis.Chronicle.ExternalServices;

// The Kernel acquires the token with its own identity, for the scope the operator approved.
await eventStore.ExternalServices.Register("OrdersApi", _ => _
    .Http("https://orders.example.com")
    .WithManagedIdentity("api://<orders-application-id>/.default"));

// A user-assigned identity names its client id.
await eventStore.ExternalServices.Register("BillingApi", _ => _
    .Http("https://billing.example.com")
    .WithManagedIdentity("api://<billing-application-id>/.default", "<managed-identity-client-id>"));
```

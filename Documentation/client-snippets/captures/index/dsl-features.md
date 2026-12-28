```csharp
using Cratis.Chronicle.Captures;
using Cratis.Chronicle.Events;

[EventType]
public record CapturesIndexCustomerChanged(string FirstName, string LastName);

[EventType]
public record CapturesIndexBillingAddressChanged(string Street);

[EventType]
public record CapturesIndexItemAdded(string LineNumber);

// This shows the authoring syntax, not an executable capture: the engine rejects map, nested and
// children constructs during validation.
public class CapturesIndexCustomerCapture : ICapturer
{
    public void Define(ICaptureBuilder builder) => builder
        .FromApi("CustomersApi", _ => _.PollEvery("5m"))
        .Key("customerId")
        .Map(_ => _
            .Rename("fornavn", "fullName")
            .Translate("status", "status", entries => entries
                .Map("aktiv", "active")
                .Map("inaktiv", "inactive")))
        .Append<CapturesIndexCustomerChanged>(_ => _
            .WhenAnyOf("firstName", "lastName")
            .Set(e => e.FirstName, "$.firstName"))
        .Nested("billingAddress", nested => nested
            .Map(_ => _.Rename("fakturaAdresse.gate", "street"))
            .Append<CapturesIndexBillingAddressChanged>(_ => _
                .WhenPropertyChanges("street")
                .Set(e => e.Street, "$.street")))
        .Children("lineItems", "lineNumber", children => children
            .Append<CapturesIndexItemAdded>(_ => _
                .WhenAdded()
                .Set(e => e.LineNumber, "$.lineNumber")));
}
```

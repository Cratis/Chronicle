```csharp
using Cratis.Chronicle.Captures;
using Cratis.Chronicle.Events;

[EventType]
public record CapturesIndexManageInvoiceStatusChanged(string Status);

// IEventStore does not expose capture management: the kernel's management contract takes Capture
// Declaration Language (CDL) text. The [Capture] attribute only carries an explicit, stable capture id.
[Capture("5d2b3f0e-8c1a-4f6e-9a77-1c2d3e4f5a6b")]
public class CapturesIndexManageInvoiceCapture : ICapturer
{
    public void Define(ICaptureBuilder builder) => builder
        .FromApi("InvoicingApi", _ => _
            .OnRoute("/invoices")
            .PollEvery("10m"))
        .Key("id")
        .Append<CapturesIndexManageInvoiceStatusChanged>(_ => _
            .WhenPropertyChanges("status")
            .Set(e => e.Status, "$.status"));
}
```

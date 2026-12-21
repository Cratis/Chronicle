```csharp
using Cratis.Chronicle.Captures;
using Cratis.Chronicle.Events;

[EventType]
public record CapturesIndexInvoiceStatusChanged(string Status);

public class CapturesIndexInvoiceCapture : ICapturer
{
    public void Define(ICaptureBuilder builder) => builder
        .FromApi("InvoicingApi", _ => _
            .OnRoute("/invoices")
            .PollEvery("10m"))
        .Key("id")
        .Append<CapturesIndexInvoiceStatusChanged>(_ => _
            .WhenPropertyChanges("status")
            .Set(e => e.Status, "$.status"));
}
```

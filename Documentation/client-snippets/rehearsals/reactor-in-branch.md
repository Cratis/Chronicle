```csharp
using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Reactors;

[EventType]
public record RehearsalsSampleQuoteRequested(decimal Amount);

[RunsInBranch("Simulation")]
public class RehearsalsSampleQuoteCalculator : IReactor
{
    public Task QuoteRequested(RehearsalsSampleQuoteRequested @event, EventContext context) => Task.CompletedTask;
}
```

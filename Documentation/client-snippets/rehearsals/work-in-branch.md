```csharp
using Cratis.Chronicle;
using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Events;

[EventType]
public record RehearsalsSamplePriceChanged(decimal Price);

public class RehearsalsSamplePriceSimulation(IEventStore eventStore)
{
    public async Task<IBranch> Simulate(Guid simulationId, string productId, decimal price)
    {
        var lease = new BranchLease(Duration: TimeSpan.FromHours(4), GracePeriod: TimeSpan.FromDays(1));
        var branch = await eventStore.EventLog.Branch("Simulation", simulationId, lease, tags: ["pricing"]);

        var simulation = await branch.GetEventStore();
        await simulation.EventLog.Append(productId, new RehearsalsSamplePriceChanged(price));
        return branch;
    }
}
```

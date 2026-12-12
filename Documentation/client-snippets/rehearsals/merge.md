```csharp
using Cratis.Chronicle;
using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Events;

public class RehearsalsSampleMerging(IEventStore eventStore)
{
    public async Task AcceptSimulation(Guid simulationId, IEnumerable<EventSequenceNumber> accepted)
    {
        var branch = await eventStore.Branches.Get("Simulation", simulationId);
        await branch!.Merge(accepted);
    }

    public Task PromoteStaging() => eventStore.Branches.MergeRehearsal("Staging");
}
```

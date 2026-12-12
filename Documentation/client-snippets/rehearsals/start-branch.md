```csharp
using Cratis.Chronicle;
using Cratis.Chronicle.Branches;

public class RehearsalsSampleSimulation(IEventStore eventStore)
{
    public async Task<IBranch> Start(Guid simulationId)
    {
        var lease = new BranchLease(Duration: TimeSpan.FromDays(2), GracePeriod: TimeSpan.FromDays(7));
        return await eventStore.Branches.Start("Simulation", simulationId, lease, tags: ["what-if"]);
    }

    public async Task KeepAlive(Guid simulationId)
    {
        var branch = await eventStore.Branches.Get("Simulation", simulationId);
        if (branch is { Status: BranchStatus.Active or BranchStatus.Expiring or BranchStatus.Expired })
        {
            await branch.Renew();
        }
    }
}
```

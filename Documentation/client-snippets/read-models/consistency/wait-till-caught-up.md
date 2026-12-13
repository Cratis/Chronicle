```csharp
using Cratis.Chronicle;
using Cratis.Chronicle.Projections;

public static class ProjectionFreshness
{
    public static async Task<bool> CanReadForDecision<TProjection>(IEventStore eventStore)
        where TProjection : IProjection
    {
        var result = await eventStore.Projections.WaitTillCaughtUp<TProjection>();
        return result.IsCaughtUp;
    }
}
```

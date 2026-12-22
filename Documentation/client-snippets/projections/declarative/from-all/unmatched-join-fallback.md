```csharp title="Apply FromAll mappings to unmatched join-only events"
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections;

[EventType]
public record ThingStartedForJoinFallback(Guid LinkId);

[EventType]
public record ThingLinkedForJoinFallback(string Name);

public record ThingWithJoinFallback(Guid Id, Guid LinkId, int EventCount);

public class ThingWithJoinFallbackProjection : IProjectionFor<ThingWithJoinFallback>
{
    public void Define(IProjectionBuilderFor<ThingWithJoinFallback> builder) => builder
        .From<ThingStartedForJoinFallback>(_ => _
            .Set(m => m.LinkId).To(e => e.LinkId))
        .Join<ThingLinkedForJoinFallback>(_ => _
            .On(m => m.LinkId))
        .FromAll(_ => _
            .Count(m => m.EventCount)
            .WithUnmatchedJoinFallback());
}
```

```csharp title="Opt in to the unmatched join fallback"
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Keys;
using Cratis.Chronicle.Projections.ModelBound;

[EventType]
public record ThingStartedForModelBoundFallback(Guid LinkId);

[EventType]
public record ThingLinkedForModelBoundFallback(string Name);

public record ThingSeenWithJoinFallback(
    [Key]
    Guid Id,

    [SetFrom<ThingStartedForModelBoundFallback>]
    Guid LinkId,

    [Join<ThingLinkedForModelBoundFallback>(
        on: nameof(LinkId),
        eventPropertyName: nameof(ThingLinkedForModelBoundFallback.Name))]
    string LinkName,

    [property: FromAll(contextProperty: "Occurred", UnmatchedJoinFallback = true)]
    DateTimeOffset LastSeen);
```

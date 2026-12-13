```csharp
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Reactors;

[EventType]
public record DecisionReadsReservationConfirmed(Isbn Isbn);

public record DecisionReadsBookInventory(int InStock);

public class DecisionReadsReservationReactor(IDecisionReads decisionReads) : IReactor
{
    public async Task<EventsWithDecisionReads> BookReserved(BookReserved @event, EventContext context)
    {
        var inventory = await decisionReads.GetDetached<DecisionReadsBookInventory>(new ReadModelKey(@event.Isbn.Value));

        return new(
            [new EventForEventSourceId(context.EventSourceId, new DecisionReadsReservationConfirmed(@event.Isbn))],
            [inventory]);
    }
}
```

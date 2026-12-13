```csharp
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Reactors;

[EventType]
public record ReservationConfirmed(Isbn Isbn);

public class ReservationConfirmationReactor(IDecisionReads decisionReads) : IReactor
{
    public async Task<EventsWithDecisionReads> BookReserved(BookReserved @event, EventContext context)
    {
        var inventory = await decisionReads.GetDetached<BookInventory>(new ReadModelKey(@event.Isbn.Value));

        return new(
            [new EventForEventSourceId(context.EventSourceId, new ReservationConfirmed(@event.Isbn))],
            [inventory]);
    }
}
```

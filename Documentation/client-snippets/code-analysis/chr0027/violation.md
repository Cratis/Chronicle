```csharp
using Cratis.Chronicle.Events;

// Error CHR0027: Chr0027PlaceOrder both implements ICanProvideEventStreamId and declares a
// non-null [EventStreamId] — the command throws AmbiguousEventStreamId when its stream id is resolved. Remove one;
// use [EventStreamId(null)] to defer to the interface.
[EventStreamId("orders")]
public class Chr0027PlaceOrder : ICanProvideEventStreamId
{
    public EventStreamId GetEventStreamId() => "orders";
}
```

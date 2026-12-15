```csharp
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Events;

[EventType]
public record TrialGrantedWithEnd(int Days, string EndsAt);

[EventType]
public record TrialExpiredWithEnd(string EndsAt);

public class TrialGrantService(IEventLog eventLog)
{
    public async Task<bool> GrantTrialWithEnd(string vesselId, int days)
    {
        var endsAt = DateTimeOffset.UtcNow.AddDays(days);

        var result = await eventLog.AppendManyWithSchedules(
            [new EventForEventSourceId(vesselId, new TrialGrantedWithEnd(days, endsAt.ToString("O")))],
            [
                // The key comes from the business meaning. Granting again replaces the pending end.
                new ScheduledEvent(
                    $"trial:{vesselId}",
                    endsAt,
                    new EventForEventSourceId(vesselId, new TrialExpiredWithEnd(endsAt.ToString("O"))))
            ]);

        // Nothing was appended or scheduled unless this is true.
        return result.IsSuccess;
    }
}
```

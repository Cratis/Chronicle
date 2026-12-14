```csharp
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Events;

[EventType]
public record TrialEnded(string EndsAt);

public class TrialService(IEventLog eventLog)
{
    public async Task GrantTrial(string vesselId, int days)
    {
        if (!eventLog.SupportsScheduledAppends)
        {
            // The connected kernel is too old; ScheduleAppend would throw ScheduledAppendsNotSupported.
            return;
        }

        var endsAt = DateTimeOffset.UtcNow.AddDays(days);

        // The key comes from the business meaning. Granting again replaces the pending schedule.
        var result = await eventLog.ScheduleAppend(
            $"trial:{vesselId}",
            endsAt,
            vesselId,
            new TrialEnded(endsAt.ToString("O")));

        if (result.Status == ScheduleAppendStatus.Rejected)
        {
            Console.WriteLine(string.Join(", ", result.Errors));
        }
    }
}
```

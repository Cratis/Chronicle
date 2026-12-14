```csharp
using Cratis.Chronicle.EventSequences;

public class TrialReport(IEventLog eventLog)
{
    public async Task Report(string vesselId)
    {
        var one = await eventLog.GetScheduledAppend($"trial:{vesselId}");
        if (one is { State: ScheduledAppendState.Failed })
        {
            Console.WriteLine($"{one.Key} failed after {one.Attempts} attempts: {one.LastError}");
        }

        var pending = await eventLog.GetScheduledAppends(vesselId, ScheduledAppendState.Pending);
        foreach (var schedule in pending)
        {
            Console.WriteLine($"{schedule.Key} is due {schedule.Due:O}");
        }
    }
}
```

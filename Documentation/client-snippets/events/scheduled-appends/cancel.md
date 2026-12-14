```csharp
using Cratis.Chronicle.EventSequences;

public class TrialCancellation(IEventLog eventLog)
{
    public async Task<bool> Cancel(string vesselId)
    {
        var result = await eventLog.CancelScheduledAppend($"trial:{vesselId}");

        // Cancelled now or earlier: the event is guaranteed never to be appended by this schedule.
        // Delivered or Delivering: it is too late.
        return result.IsCancelled;
    }
}
```

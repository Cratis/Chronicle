```csharp
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Testing.EventSequences;

[EventType]
public record TrialEndedInSpec(string EndsAt);

public class TrialSpecs
{
    public async Task<int> Ends_when_the_clock_passes_the_due_time()
    {
        var scenario = new EventScenario();
        await scenario.EventLog.ScheduleAppend(
            "trial:vessel-1",
            scenario.Time.Now.AddDays(14),
            "vessel-1",
            new TrialEndedInSpec("2026-12-15T10:00:00Z"));

        // Nothing is appended yet. Move the clock past the due time and the kernel appends it.
        scenario.Time.Advance(TimeSpan.FromDays(14));
        var events = await scenario.EventSequence.GetFromSequenceNumber(EventSequenceNumber.First, "vessel-1");
        return events.Count;
    }
}
```

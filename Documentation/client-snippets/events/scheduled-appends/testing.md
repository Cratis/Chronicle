```csharp
using Cratis.Chronicle.Testing.EventSequences;

var scenario = new EventScenario();
await scenario.EventLog.ScheduleAppend(
    "trial:vessel-1",
    scenario.Time.Now.AddDays(14),
    "vessel-1",
    new TrialEnded("2026-12-15T10:00:00Z"));

// Nothing is appended yet. Move the clock past the due time and the kernel appends it.
scenario.Time.Advance(TimeSpan.FromDays(14));
var events = await scenario.EventSequence.GetFromSequenceNumber(EventSequenceNumber.First, "vessel-1");
```

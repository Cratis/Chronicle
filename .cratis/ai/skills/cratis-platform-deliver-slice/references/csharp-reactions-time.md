<!-- cratis-ai-managed: skills/cratis-platform-deliver-slice/references/csharp-reactions-time.md -->
# Time and translation in a reaction in C#


## Reactions: time and translation

### Time

Time passing is not an event, and a reactor does not create a timer.

- Default: the host's scheduler (a hosted background service or an external job) appends an
  application-owned clock event, an `[EventType]` such as `DayStarted(DateTimeOffset OccurredAt)`, and
  the reactor handles it. Nothing runs until that event is appended.
- The reactor selects due work by comparing stored deadlines with the event's time, never with the wall
  clock, and passes that same time to the command that decides, so a late or retried delivery uses the
  same cutoff in both places.
- Work that became due between two clock events waits for the next one, and so does work a lagging list
  did not yet show. Choose the interval from how late the work may be.

### Translation

A translation slice turns a fact owned by another system into a command in the application's own
language. It has its own folder, holding the outside event type and the translator.

```csharp
[EventType]
public record RegistryVehicleAdded(string RegistryNumber, string Plate, string Status);

public class VehicleImport(ICommandPipeline commands) : IReactor
{
    [OnceOnly]
    public async Task Translate(RegistryVehicleAdded @event)
    {
        if (@event.Status != "ACTIVE") return;

        var result = await commands.Execute(new RegisterVehicle(@event.Plate));
        if (!result.IsSuccess) throw new VehicleImportFailed();
    }
}

public class VehicleImportFailed() : Exception("Vehicle registration failed.");
```

- The outside event type mirrors the payload with primitive fields. The slice is the only place that knows
  the other system's names and codes: the event type carries them and the translator interprets them.
- Filter, map, execute the local command, and throw when the result is not successful: a refused import
  must stay visible, not be acknowledged as done.
- Execute the same command the screen and the API use. Never add an import-specific twin: the command
  knows nothing about the other system, so its rules hold for every caller.
- Nothing else consumes the outside event. Read models project the application's own events, here the one
  `RegisterVehicle` produces.
- Declaring the event type connects nothing. An adapter in the host (a webhook or a broker consumer)
  receives the message, validates sender and payload, and appends the outside event under a stable event
  source id with a keyed append (`AppendOnce`), the key derived from the sender's message identity and never from personal data. It
  acknowledges upstream only after a confirmed append or a matching repeat; a key conflict is a different
  message under the same key and is never acknowledged as done. Keyed appends and their results:
  `cratis-chronicle-record-event` (where installed).
- A retry after a failure executes the command again. If the command creates a new identity on each
  execution, the retry creates a second entity or is refused by a uniqueness constraint. Keep a durable
  mapping from the outside key to the local identity, and decide what a repeated message means. Never
  parse an outside key as the local identity or treat equal names as the same entity. Recovering a
  partition stuck on such a retry: `cratis-chronicle-react-to-fact`.

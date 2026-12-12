```csharp
using Cratis.Chronicle.Events;

public class RehearsalsSampleEventContext
{
    public string Describe(EventContext context) => context switch
    {
        { Branch: { } branch } => $"branch {branch.Name}/{branch.Id}",
        { Rehearsal: { } rehearsal } => $"rehearsal {rehearsal}",
        _ => "production"
    };
}
```

```csharp
using Cratis.Chronicle;

public class RehearsalsSampleRegistration(IEventStore eventStore)
{
    public Task Register() => eventStore.Branches.RegisterRehearsal("Staging", allowMerge: false);
}
```

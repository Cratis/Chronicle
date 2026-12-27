```csharp
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.ReadModels;

[EventType]
public record TimesOfDayShiftPlanned(TimeOnly Start, TimeOnly End);

[TimesOfDayAsText]
[FromEvent<TimesOfDayShiftPlanned>]
public record TimesOfDayShift(Guid Id, TimeOnly Start, TimeOnly End);
```

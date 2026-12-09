```csharp
public record Person(
    [Key] Guid Id,
    [SetFromTemplate<PersonRegistered>("${FirstName} ${LastName}")] string FullName);
```

```csharp
builder.From<PersonRegistered>(_ => _
    .Set(m => m.FullName).ToTemplate("${FirstName} ${LastName}"));
```

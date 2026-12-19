<!-- cratis-ai-managed: skills/cratis-specifications-exercise-backend/references/csharp-relational.md -->
# Specs over an EF Core context

Lead with a real context over a fresh, open `SqliteConnection`, so the subject exercises real EF behavior. Substitute only to simulate a failure the real database will not produce.

For a write failure, build the options and substitute the context. The context must be non-sealed with an accessible constructor, and only virtual members can be substituted:

```csharp
using NSubstitute.ExceptionExtensions;

var options = new DbContextOptionsBuilder<OrdersDbContext>().UseSqlite(connection).Options;
var db = Substitute.For<OrdersDbContext>(options);
db.SaveChangesAsync(Arg.Any<CancellationToken>())
    .ThrowsAsync(new DbUpdateException("Simulated failure"));
```

Exercise the caller, await it, and assert the refusal or recovery it promises. Configure the `SaveChanges` overload the subject actually calls; configuring the other one does nothing.

<!-- cratis-ai-managed: skills/cratis-arc-select-backend-sdk/references/csharp.md -->
# C#: prove a command in ASP.NET Core

Use `Cratis.Arc` in the ASP.NET Core service that owns the operation. In a new service, start with `dotnet new web -n Dispatch`, enter `Dispatch`, and run `dotnet add package Cratis.Arc`. Use a .NET SDK compatible with the package and its analyzers. Neither a proxy generator nor an event store is required for this probe. Only when the service is not an ASP.NET Core application, host the same commands with `ArcApplication.CreateBuilder(args)`, `builder.AddCratisArc()` and `app.UseCratisArc()` instead. For that host and broader host configuration use `cratis-arc-host-application`.

## Wire the command

In `Program.cs`, register the handler dependency before building the host:

```csharp
using Dispatch;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<TicketSequence>();
builder.AddCratisArc();
var app = builder.Build();
app.UseCratisArc();
await app.RunAsync();
```

Put these public types in the service project. Arc discovers the attributed command; JSON supplies `Desk` and dependency injection supplies `TicketSequence` to `Handle`. The counter is intentionally process-local. Anonymous access is intentional for this local probe only; exercise an existing service with its real credentials and policies.

```csharp
using Cratis.Arc.Authorization;
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;
using FluentValidation;

namespace Dispatch;

[Command, AllowAnonymous]
public record IssueTicket(string Desk)
{
    public int Handle(TicketSequence sequence) => sequence.Next();
}

public class IssueTicketValidator : CommandValidator<IssueTicket>
{
    public IssueTicketValidator() => RuleFor(ticket => ticket.Desk).NotEmpty();
}

public class TicketSequence
{
    int _last;
    public int Next() => Interlocked.Increment(ref _last);
}
```

## Check what a caller sees

Start a fresh instance with `dotnet run --urls http://localhost:5050`. By default the route uses the `api` prefix, namespace segments, and the kebab-case command name. In another shell, run in order with no competing requests:

```sh
url=http://localhost:5050/api/dispatch/issue-ticket
curl -i --json '{"desk":"north"}' "$url"
curl -i --json '{"desk":""}' "$url"
curl -i --json '{"desk":"north"}' "$url/validate"
curl -i --json '{"desk":"south"}' "$url"
```

The first POST should return `isSuccess: true` and `response: 1`. The second should return `isValid: false`, `isSuccess: false` and a nonempty `validationResults`. The third checks validation without executing. The last response must be `2`: neither the rejection nor the validation probe issued a ticket. `CommandResult.IsSuccess` requires authorization, no validation results and no exception messages; a status code alone does not prove the effect.

If the route is missing, check command discovery and the configured route before changing the JSON. For an existing MVC action, keep its actual method, route, authorization and contract; do not assume a model-bound `/validate` endpoint. When sharing a client across services, replay the success and rejection against each service and compare status, JSON casing, response value and failure fields.

## Not supported in this SDK

- Inferring a durable write or Chronicle append from a successful `CommandResult`: the counter resets on restart. For durable state, configure the intended store and independently read the saved record; for event sourcing, choose the integration using `cratis-chronicle-select-client` and verify the event in the intended stream.

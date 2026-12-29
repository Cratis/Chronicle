<!-- cratis-ai-managed: skills/cratis-arc-write-localized-text/references/csharp.md -->
# Messages the server words

## Contents

- Default: send an ID, render on the client
- Authored failures from an exception
- Option: server-rendered text with `.resx`

The setup of the backend languages is in `cratis-arc-localize-application`. IDs, names and the resource below are illustrative.

## Default: send an ID, render on the client

The client renders text from its own catalog, so the server sends an ID with arguments and keeps English prose only as a fallback. Write the ID as `app.<feature>.<name>` and the message in `messages.en.json` like any other message; see [IDs and translator context](ids-and-context.md).

```csharp
using Cratis.Arc.Validation;

RuleFor(booking => booking.SeatCount)
    .Must(count => count <= remaining)
    .WithMessage($"Seats remaining: {remaining}.")
    .WithArcMessage("app.booking.seatsRemaining", new Dictionary<string, object> { ["count"] = remaining });
```

- `WithMessage` keeps the fallback prose; `WithArcMessage(messageId, messageArguments?, state?)` attaches the ID. Pass caller state to `WithArcMessage` instead of chaining `WithState`.
- The ID is nonblank and trimmed; a blank or untrimmed ID is dropped and the client uses its normal validation fallback. Arguments are named strings, booleans, JavaScript-safe integers (at most 9007199254740991 in magnitude) and non-integer finite numbers, so write the message with the same names: `"{count, plural, one {# seat remains.} other {# seats remain.}}"`.
- A command can return `ValidationResult.Error(...) with { MessageId = ..., MessageArguments = ... }` instead.
- Arguments reach every caller and may be logged: pass only values safe to show, never input a user entered or diagnostic detail.
- The ID is for display. Clients decide by `reason` and `reasonDetail`, never by the ID or the prose.

## Authored failures from an exception

For an exception your application recognizes and deliberately makes public, the exception response mapper supplies the feedback:

```csharp
new ExceptionResponse(
    HttpStatusCode.ServiceUnavailable,
    "namespace_closing",
    new Dictionary<string, string> { ["Retry-After"] = "5" },
    new PublicFailureFeedback(
        "app.storage.temporarilyUnavailable",
        new Dictionary<string, object> { ["seconds"] = 5 }));
```

`PublicFailureFeedback` lives in `Cratis.Arc.Exceptions`. Use a constant ID and arguments that are safe for every caller, and never copy exception text, `Exception.Data` or rejected input into them. The client shows the feedback only when its catalog can format the ID, and otherwise keeps its generic failure text. How the client renders both kinds is in `cratis-arc-localize-application` (`references/typescript.md`).

## Option: server-rendered text with `.resx`

Use `.resx` resources only for text the server itself renders, for example a server-worded validation message. The lambda form, resolved at validation time, is in `cratis-arc-localize-application` (`references/csharp.md`, Refusals). Such text is invisible to `cratis-l10n check`, so keep its wording rules the same: whole sentences, named values and one resource entry per meaning.

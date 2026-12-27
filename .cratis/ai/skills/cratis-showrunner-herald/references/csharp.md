<!-- cratis-ai-managed: skills/cratis-showrunner-herald/references/csharp.md -->
# Herald in C#

## Contents

- Prerequisites
- Register
- Options
- Templates and images
- Send
- Follow the outcome
- Report a bounce
- Folder transport
- Custom transport
- Manual delivery
- Lower-level helpers
- Integration specs
- Gotchas
- Not supported in this SDK

## Prerequisites

- Reference the `Cratis.Showrunner.Herald` package. It brings `Cratis.Showrunner.Herald.Contracts`, which holds the outcome events and their concepts.
- The host is a Chronicle client registered with `AddCratis()` (Arc) or `AddCratisChronicle()`. Chronicle discovers Herald's event types and its `QueuedEmail` read model through type discovery of referenced `Cratis` packages; register nothing else.

| Namespace | Types |
| --- | --- |
| `Microsoft.Extensions.Hosting`, `Microsoft.Extensions.DependencyInjection` | `AddHerald` |
| `Cratis.Showrunner.Herald` | `HeraldOptions`, `EmailSenderOptions`, `EmailLookOptions`, `SmtpOptions`, `EmailRetryOptions`, `EmailTransportKind`, `SmtpSecurity` |
| `Cratis.Showrunner.Herald.Sending` | `IEmails`, `EmailRequest`, `EmailNotQueued`, `EmailQueued`, `EmailAttemptFailed`, `EmailAttemptStarted`, `QueuedEmail`, `EmailDelivery`, `HeraldEventStore`, `EmailValues`, `FailureReasons` |
| `Cratis.Showrunner.Herald.Contracts.Emails` | `EmailSent`, `EmailFailed`, `EmailBounced`, `EmailId`, `EmailKind`, `EmailLanguage`, `FailureReason` |
| `Cratis.Showrunner.Herald.Rendering` | `EmailCannotBeRendered`, `EmailImage`, `EmailRenderer`, `RenderedEmail`, `TemplateStore`, `EmailTemplate`, `EmailManifest`, `EmailValueDeclaration`, `TemplateTags`, `EmailImages`, `PlainText` |
| `Cratis.Showrunner.Herald.Transport` | `IEmailTransport`, `EmailMessage`, `EmailAddress`, `EmailTransportException`, `MimeMessages` |

`EmailKind`, `EmailLanguage` and `FailureReason` convert implicitly from `string`, and `EmailId` from `Guid`. Use the id returned by `Send`; `EmailId.New()` creates a fresh id for fixtures, not a key you can pass to `Send`.

## Register

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddCratis();
builder.AddHerald(herald =>
{
    var emails = Path.Combine(builder.Environment.ContentRootPath, "Emails");
    herald.TemplatesFolder = emails;
    herald.ImagesFolder = Path.Combine(emails, "images");
    herald.Sender = new() { Address = builder.Configuration["Herald:Sender"] ?? string.Empty, Name = "Ledger" };
    herald.Smtp = new()
    {
        Host = builder.Configuration["Herald:SmtpHost"] ?? string.Empty,
        UserName = builder.Configuration["Herald:SmtpUserName"] ?? string.Empty,
        Password = builder.Configuration["Herald:SmtpPassword"] ?? string.Empty
    };
});
```

- `AddHerald(Action<HeraldOptions>)` extends any `IHostApplicationBuilder` (returns the builder) and `IServiceCollection` (for a host where only the services are at hand). Its order relative to `AddCratis` does not matter.
- It registers `IEmails` and a hosted background worker that delivers and retries.
- Options are validated when the host starts. A failure is an `OptionsValidationException` whose message names the option, such as "set HeraldOptions.TemplatesFolder in AddHerald to a folder that exists".
- Set `ImagesFolder` only when a template uses `cid:` images.
- Read string options with `?? string.Empty`, never `!`: a null option fails start-up with a null reference instead of the message that names it.
- The password comes from configuration backed by the environment or a secret store, never a literal.

## Options

Set only what differs from the default. `Sender`, `Look`, `Smtp` and `Retry` are objects; members left out of `new() { ... }` keep their defaults, and assigning a single member (`herald.Smtp.Host = ...`) works too.

| Option | Type and default | Rule |
| --- | --- | --- |
| `TemplatesFolder` | `string`, none | Required; must exist. |
| `ImagesFolder` | `string`, none | Must exist when set. |
| `DefaultLanguage` | `EmailLanguage`, `"en"` | A culture name; the last fallback. Not checked at startup. Lookup validates the syntax of both requested and default names; rendering validates the selected template’s culture. |
| `Sender.Address` | `string`, none | Required; an email address. |
| `Sender.Name` | `string`, empty | Display name beside the address. |
| `Sender.ReplyTo` | `string`, empty | An email address when set. |
| `Look.BrandColor` | `string`, `"#2563eb"` | `#rrggbb`; templates read `{{look.brandColor}}`. |
| `Look.Footer` | `string`, empty | Templates read `{{look.footer}}`. |
| `Transport` | `EmailTransportKind.Smtp` | `EmailTransportKind.Folder` writes `.eml` files. |
| `Smtp.Host` | `string`, none | Required while `Transport` is SMTP. |
| `Smtp.Port` | `int`, `587` | 1–65535. |
| `Smtp.Security` | `SmtpSecurity.StartTls` | `SmtpSecurity.Tls` (usually port 465) or `SmtpSecurity.None` (local relay only). |
| `Smtp.UserName`, `Smtp.Password` | `string`, empty | Signs in when the user name is set. |
| `PickupFolder` | `string`, none | Required while `Transport` is folder; created when missing. |
| `Retry.MaxAttempts` | `int`, `6` | Above zero. |
| `Retry.InitialDelay` | `TimeSpan`, 30 seconds | Above zero; doubles after each failure. |
| `Retry.MaxDelay` | `TimeSpan`, 1 hour | Not shorter than `InitialDelay`. |
| `Retry.AttemptTimeout` | `TimeSpan`, 5 minutes | An attempt with no outcome after this is delivered again. |
| `PollingInterval` | `TimeSpan`, 5 seconds | Above zero. |
| `Namespace` | `EventStoreNamespaceName.Default` | The namespace of every Herald fact. |
| `EventStore` | `EventStoreName.NotSet` | Not set means the `IEventStore` the Chronicle registration provides, else `ChronicleClientOptions.EventStore`. Set it only to record in another store, or when facts land in an unexpected store. |

`SmtpOptions.ToString()` gives host, port and security, not credentials. Do not log the options object through structured destructuring.

## Templates and images

Before registering or testing a kind, follow the [manifest, template and image conventions](csharp-templates-and-images.md).

## Send

The default is a reactor on the fact that decides the email:

```csharp
[Reactor("invitation-emails")]
[StartAtTail]
[OnceOnly]
public class InvitationEmails(IEmails emails) : IReactor
{
    public Task Issued(InvitationIssued @event, EventContext context) =>
        emails.Send(new EmailRequest(
            Kind: "invitation",
            About: context.EventSourceId,
            To: @event.Email,
            Values: new Dictionary<string, string>
            {
                ["invitation.link"] = @event.Link,
                ["invitation.expiresAt"] = @event.ExpiresAt.ToString("O"),
                ["inviter.name"] = @event.InviterName
            })
        {
            ToName = @event.Name,
            Language = @event.Language
        });
}
```

- Give the reactor a stable `[Reactor]` id. `[StartAtTail]` skips historical catch-up on first registration; use it when old facts must not trigger mail. `[OnceOnly]` excludes replay, not retries or redelivery. See `cratis-chronicle-react-to-fact`.
- `IEmails.Send(EmailRequest, CancellationToken)` returns `Task<EmailId>` once `EmailQueued` is appended. Return or await it so a failure reaches the caller.
- `EmailRequest(EmailKind Kind, EventSourceId About, string To, IReadOnlyDictionary<string, string> Values)`, with optional init members:
  - `ToName` (`string`, empty) — the display name. `To` also accepts `Name <address>`, but only the address is kept.
  - `Language` (`EmailLanguage?`) — null or empty means the default language.
  - `Subject` (`Cratis.Chronicle.Subject?`) — the compliance subject when it is not `About`; converts from `string`, `Guid` and `EventSourceId`.
- `Values` holds strings only, keyed by the manifest's names. Pass dates as ISO 8601 (`ToString("O")`) and let the template format them; leave out optional values that have no content.
- `EmailCannotBeRendered` (`Rendering`) means an invalid address, an unknown kind, or a template, value or image problem; use its diagnostic to fix the request or template, but do not expose raw diagnostics to users. `EmailNotQueued` (`Sending`) means the event log refused the append. Either way nothing was queued. A throw from a reactor handler fails that event source's partition (see failed partitions in `cratis-chronicle-react-to-fact`).
- From an Arc command, take `IEmails` as a `Handle` parameter and await `Send` (see `cratis-arc-declare-command`). Prefer the reactor when the command also appends the deciding fact, so the email follows the fact rather than racing it.
- This example shows replay protection only. When duplicates matter, also guard `Send` with a durable caller-side strategy: claim a stable key for the deciding fact or logical email intent, serialize competing claims, and record the returned id on success. On an uncertain result, reconcile with `EmailQueued` in the resolved scope rather than blindly sending again. If the application cannot correlate the uncertain append, choose explicitly between possible loss and possible duplication. `Send` appends with a fresh id and no idempotency key; a separate caller record cannot make that append atomic or guarantee exactly-once enqueue.

## Follow the outcome

Project the contract events by `EmailId`, keeping `About` separately. Use `Cratis.Chronicle.Keys` and `Cratis.Chronicle.Projections.ModelBound` for the annotations:

```csharp
[FromEvent<EmailSent>(key: nameof(EmailSent.EmailId))]
[FromEvent<EmailFailed>(key: nameof(EmailFailed.EmailId))]
public record InvitationEmail(
    [property: Key] EmailId EmailId,
    [property: SetFromContext<EmailSent>(nameof(EventContext.EventSourceId))]
    [property: SetFromContext<EmailFailed>(nameof(EventContext.EventSourceId))] EventSourceId About,
    [property: SetFromContext<EmailSent>(nameof(EventContext.Occurred))] DateTimeOffset? SentAt,
    [property: SetFrom<EmailFailed>] FailureReason? Reason);
```

Or react, filtering on the kind when several kinds share an event source:

```csharp
[Reactor("invitation-email-failures")]
public class InvitationEmailFailures(IInvitationDesk desk) : IReactor
{
    public Task Failed(EmailFailed @event, EventContext context) =>
        @event.Kind.Value == "invitation" ? desk.Flag(context.EventSourceId, @event.EmailId, @event.Reason) : Task.CompletedTask;
}
```

- `EmailSent(EmailId EmailId, EmailKind Kind, EmailLanguage Language, int Attempts)` — `Language` is the template actually used.
- `EmailFailed(EmailId EmailId, EmailKind Kind, EmailLanguage Language, FailureReason Reason, int Attempts)` — `Language` is the one requested; `Attempts` counts transport attempts, so zero means rendering failed before the first attempt; it does not prove a file changed.
- `EmailBounced(EmailId EmailId, EmailKind Kind, FailureReason Reason)`.
- Herald’s own events are for diagnosis, not projection: `EmailQueued(EmailId EmailId, EmailKind Kind, EmailLanguage Language, RecipientAddress Address, RecipientName Name, EmailValues Values, DateTimeOffset QueuedAt)`, whose address, name and values are `[PII]` concepts, and `EmailAttemptFailed(EmailId EmailId, int Attempt, FailureReason Reason, DateTimeOffset NextAttemptAt)`, and `EmailAttemptStarted(EmailId EmailId, int Attempt)`.

For either event-log or read-model queries, resolve the registered `HeraldEventStore` and `IOptions<HeraldOptions>` from DI; use both values even with the default namespace:

```csharp
var store = await client.GetEventStore(heraldEventStore.Name, heraldOptions.Value.Namespace);
var facts = await store.EventLog.GetFromSequenceNumber(EventSequenceNumber.First, invitationId);
var retries = facts.Select(fact => fact.Content).OfType<EmailAttemptFailed>()
    .Where(attempt => attempt.EmailId == emailId);
```

- `QueuedEmail(EmailId EmailId, EventSourceId About, DateTimeOffset QueuedAt)` is a materialized view of unsettled mail. `store.ReadModels.GetInstances<QueuedEmail>()` reads the sink without an event count; the worker uses it for candidate discovery. For a paged operations view use `store.ReadModels.Materialized.GetInstances<QueuedEmail>(skip, take)`. A lagging or rebuilding sink can delay discovery, and a stale row does not authorize another send: the worker checks each candidate against the event log.

## Report a bounce

```csharp
await emails.Bounced(invitationId, emailId, "invitation", "Mailbox does not exist");
```

`Bounced(EventSourceId about, EmailId emailId, EmailKind kind, FailureReason reason, CancellationToken)` appends `EmailBounced` against `about` as reported; it throws `EmailNotQueued` when the append is refused. Correlate the provider bounce to the original `EmailSent` by email id. Herald stores the supplied reason verbatim, with no delivery masking: pass a short application-authored reason, never personal data, credentials or raw provider payloads.

## Folder transport

```csharp
herald.Transport = EmailTransportKind.Folder;
herald.PickupFolder = Path.Combine(builder.Environment.ContentRootPath, "outbox");
```

Each delivery writes one `{yyyyMMdd-HHmmss-fff}-{guid}.eml` file and records `EmailSent` as SMTP would. Switch on the environment so production keeps SMTP; the folder transport itself makes no mail network calls. Stage-rendered onboarding already registers Herald: Stage selects `Folder` when `CRATIS_MAIL_PICKUP_FOLDER` is nonempty, and the CLI supplies it for local onboarding without a mail server. Do not add another registration.

## Custom transport

Implement `IEmailTransport` and register it before `AddHerald`; Herald then uses it in place of SMTP and the folder:

```csharp
public class ProviderTransport(IProviderClient provider) : IEmailTransport
{
    public async Task Send(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var response = await provider.Send(message, cancellationToken);
        if (response.RecipientRejected)
        {
            throw new EmailTransportException("The provider rejected the recipient.", permanent: true);
        }
    }
}

builder.Services.AddSingleton<IEmailTransport, ProviderTransport>();
builder.AddHerald(herald => { /* as in Register */ });
```

- `EmailMessage(EmailAddress From, EmailAddress To, EmailAddress? ReplyTo, string Subject, string Html, string Text, IReadOnlyList<EmailImage> Images)`; `EmailAddress(string Address, string Name)` with the name empty when unknown; `EmailImage(string Name, string MediaType, ReadOnlyMemory<byte> Content)`. The HTML refers to each image as `cid:{Name}`: send the images as inline parts under that content id.
- When the provider accepts raw MIME, `MimeMessages.From(message)` returns the MimeKit `MimeMessage` SMTP would send (text and HTML alternatives, images as related parts with content ids rewritten to match). Dispose it after sending.
- Complete the task when the provider has accepted the message. `EmailTransportException(message, permanent, innerException)` with `permanent: true` records `EmailFailed` at once; `permanent: false`, or any other exception, is retried.
- Use short application-authored `EmailTransportException` messages with no personal data, credentials or provider payloads. `FailureReasons.For` keeps render and transport exception messages (otherwise only the exception type), replaces line breaks with spaces, masks only the literal recipient address and configured SMTP password, case-insensitively, and caps the result at 300 characters. It is not a provider-payload sanitizer.
- Start-up validation still checks the options of the selected `Transport`. Leave it at SMTP and set `Smtp.Host` (the provider's host name reads naturally; it is not used), or start-up stops.

## Manual delivery

Use the registered `EmailDelivery` only when a controlled spec or host owns delivery instead of the worker. Concurrent workers do not run the same attempt (each is taken once through `EmailAttemptStarted`), but delivery is at-least-once: an email can still be sent more than once.

- `DeliverDue(CancellationToken)` returns `Task<int>`: one pass over sink candidates in queue-time order, returning the number selected, not the number sent.
- `Deliver(IEventStore store, EventSourceId about, EmailId id, CancellationToken)` returns `Task`: bypasses candidate discovery but still skips missing, settled, not-yet-due or mail with an attempt in progress (taken within `Retry.AttemptTimeout`). Pass the resolved Herald store and namespace as in Follow the outcome.
- `EmailRetryOptions.DelayAfter(int attempt)` returns the capped wait for a failed attempt; use it to predict retry timing without starting the worker. The first failed attempt is 1.

## Lower-level helpers

Prefer `IEmails.Send` in the application and `EmailRenderer.Render` to verify a whole template. For narrower diagnostics or tooling:

- `HeraldEventStore.Name` gives the effective store name; `HeraldEventStore.ForClientOptions(chronicle, options)` builds a resolver from Chronicle client and Herald options alone, without consulting a host’s registered `IEventStore`.
- `TemplateStore.Find(EmailKind kind, EmailLanguage? language)` returns the selected `EmailTemplate(Kind, Language, Manifest, Subject, PreviewText, Body)`, after lookup and tag checks but without rendering.
- `EmailManifest.Parse(EmailKind kind, string json)` returns a manifest with `Values` (`EmailValueDeclaration(Name, Required)`); `manifest.Accepts(string name)` checks a declared name or built-in look value, not whether a request supplies it.
- `TemplateTags.Check(EmailKind kind, string part, string text, EmailManifest manifest)` checks supported tags and known names in a subject, preview or body; a full render is still needed to test the template.
- `EmailImages.ReferencedBy(string html)` resolves distinct `cid:` image names to `IReadOnlyList<EmailImage>` from the configured images folder.
- `PlainText.From(string html)` returns a standalone plain-text alternative from HTML.
- `EmailValues.From(values)` converts a string dictionary to queued JSON; `ToDictionary()` reads it back and `EmailValues.None` represents an empty object. Keep these values out of logs.

## Integration specs

Run the real host against a Chronicle instance with the folder transport and short timings, then wait for the fact:

```csharp
builder.AddHerald(herald =>
{
    herald.TemplatesFolder = templates;
    herald.Sender = new() { Address = "noreply@example.com" };
    herald.Transport = EmailTransportKind.Folder;
    herald.PickupFolder = outbox;
    herald.PollingInterval = TimeSpan.FromMilliseconds(300);
    herald.Retry = new() { InitialDelay = TimeSpan.FromSeconds(1), MaxDelay = TimeSpan.FromSeconds(2) };
});
```

Use an isolated pickup folder. Send one request through the host’s `IEmails` and keep the returned `EmailId`. In the resolved scope, poll `store.EventLog.GetFromSequenceNumber(EventSequenceNumber.First, about)` with a timeout; stop only at `EmailSent` or `EmailFailed` with that id. Fail with the matching diagnostic on `EmailFailed`; inspect the `.eml` only after matching `EmailSent`. In a unit spec of the sending reactor, substitute `IEmails` and assert the `EmailRequest` it received.

- Herald takes its clock from the registered `TimeProvider` (the system clock unless one is registered before `AddHerald`). With a fake one, advance it past both the retry delay and `PollingInterval`, because the worker waits on the same clock.
- To check a template without Chronicle, build a `ServiceCollection`, call `AddHerald` with options that pass validation (templates folder, sender, folder transport and pickup folder), resolve `EmailRenderer` and call `Render(kind, language, values)` with `null` for the default language. It applies the same rendering checks as `Send` (not recipient validation) and returns `RenderedEmail(Kind, Language, Subject, Html, Text, Images)`, where `Language` is the template used; a problem throws `EmailCannotBeRendered`.

## Gotchas

- The returned `EmailId` means queued, not delivered; wait for `EmailSent`.
- A value the manifest does not declare, or a missing required one, throws before anything is queued.
- Null or empty `Language` uses the default language. A syntactically valid request can fall back even if its culture is unknown; only the selected language must be a known culture.
- Every host that calls `AddHerald` runs the delivery worker; each attempt is taken once through `EmailAttemptStarted`, so instances do not run the same attempt. Delivery is at-least-once: a send can succeed and its `EmailSent` recording fail or the instance stop first, and an attempt left without an outcome is retried after `Retry.AttemptTimeout`, so the same email can be sent more than once.
- Read outcomes from the resolved store as well as the configured `Namespace`; even the default namespace can be in an overridden store.
- Template and image files are read again at delivery. A render failure may indicate a removed or changed file; inspect lookup, data and image references rather than assuming a file changed.

## Not supported in this SDK

- Several recipients, CC or BCC: `To` takes one address. Send one request per recipient; each gets its own email id and facts.
- File attachments: only inline `cid:` images are carried. Link to the file instead.
- Deduplication on `Send`: there is no idempotency key. Guard the caller as in Send.
- Scheduling or cancelling a queued email: `IEmails` has only `Send` and `Bounced`. Send when the email is due, and decide before sending.
- A compliance subject on a bounce: `Bounced` takes none. Keep its reason free of personal data; do not expect erasure to remove it.
- A namespace per tenant: `Namespace` is one value for all facts.
- Turning off SMTP certificate validation: no option exists. Use a trusted certificate, or the folder transport locally.
- Binding options from a configuration section: `AddHerald` takes only the configure delegate. Read each value from configuration inside it.

---
name: cratis-showrunner-herald
description: Use when a Cratis .NET application sends application email with Herald. Not for designing onboarding and invitation flows (use cratis-onboarding-runtime).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-showrunner-herald/SKILL.md -->

# Herald email

Herald sends the email an application needs from template and image files, and records every
email as a fact. It is a **library** that runs in the application's process and keeps its state
as events in the application's own Chronicle event store. It is not a service.

Use `Cratis.Showrunner.Herald` in a Chronicle client application. Herald records facts in the host event store. Set `HeraldOptions.EventStore` only to override that store.

## Add it

```csharp
builder.AddCratis();
builder.AddHerald(herald =>
{
    herald.TemplatesFolder = Path.Combine(builder.Environment.ContentRootPath, "Emails");
    herald.Sender = new() { Address = builder.Configuration["Herald:Sender"]!, Name = "Ledger" };
    herald.Smtp = new()
    {
        Host = builder.Configuration["Herald:SmtpHost"]!,
        UserName = builder.Configuration["Herald:SmtpUserName"]!,
        Password = builder.Configuration["Herald:SmtpPassword"]!
    };
});
```

- **Take the sender, host, user name and password from configuration, never literals.** For a
  Screenplay application these are the `onboarding.email.*` environment values (see `cratis-environments-and-secrets` in `cratis/cli`), and the
  password is a secret that never enters source, a log, an event or the transcript.
- `TemplatesFolder` is required and must exist; `Sender.Address` is required. Options are
  validated at startup and the error names the option.
- Defaults worth knowing: `DefaultLanguage` `en`, `Transport` `Smtp`, `Smtp.Security` `StartTls`,
  `Retry.MaxAttempts` 6, `PollingInterval` 5 seconds. Read [options](references/options.md) for the full table.
- A `signupDeclined` email is sent from `OrganizationRegistrationDeclined` with the reviewer's message as a value; see `cratis-onboarding-runtime` (in `cratis/modeling/screenplay-stage`).
- Chronicle finds Herald's events through type discovery of referenced `Cratis*` packages.
- Run the worker in **one** application instance: delivery is at least once.

## Send

```csharp
await emails.Send(new EmailRequest(
    Kind: "invitation",
    About: context.EventSourceId,
    To: @event.Email,
    Values: new Dictionary<string, string> { ["invitation.link"] = @event.Link })
{
    ToName = @event.Name,
    Language = @event.Language
});
```

Send from where the decision is made: a reactor on the fact that an invitation was issued, or an
Arc command. `Send` renders first and throws `EmailCannotBeRendered` without queuing anything when
a template, value or image is wrong; otherwise it appends `EmailQueued` against `About`, returns
the `EmailId` and does not wait for the server. The recipient and `Values` are durable personal data; even a link can be a credential.
Erasure is associated with `About` unless `Subject` names a different subject.
Choose that subject before using real invitation tokens. Report a bounce with
`emails.Bounced(about, emailId, kind, reason)` and leave the address out of the reason.

## Templates and images

A kind is lowercase letters, digits and dashes. The folder holds `{kind}.json` (the manifest of
accepted values) and `{kind}.{language}.html` per language. Read
[templates and images](references/templates-and-images.md) before writing either.

- Templates are strict Handlebars with only `{{value}}`, `{{#if value}}…{{else}}…{{/if}}` and `{{date value "format"}}`. Triple braces, partials and other helpers are refused.
- A value the manifest does not declare is an error. Body substitutions are HTML-encoded; the subject is plain text.
- Leave the default template image-free. For inline images, configure `ImagesFolder` and use `cid:` references.

## Facts and delivery

`EmailSent`, `EmailFailed` and `EmailBounced` are in `Cratis.Showrunner.Herald.Contracts`, carry
the `EmailId`, and never the recipient or a value; project and react to them. They are not
`[Public]`: they live in the event log so the application's own projections can follow them.
`EmailQueued` and `EmailAttemptFailed` are Herald's own. A change to a released event is a new generation, not an edit.

Choose the folder transport for local development or specs that must not send mail: set `Transport = EmailTransportKind.Folder` and `PickupFolder`. Delivery writes an `.eml` file instead of sending mail; the host still writes to its configured event store. Choose a custom transport only for a provider API: register
a custom `IEmailTransport` before `AddHerald`.

## Pitfalls

- Hard-coding the SMTP password in `AddHerald` or committing it: read it from configuration or the environment.
- Sending a new kind without its manifest, or with a value the manifest lacks: `EmailCannotBeRendered`.
- Putting a remote `https://` image in a template: use `cid:`.
- Running two worker instances: duplicate deliveries.

## Verify

1. `dotnet build` is clean and the host starts: option errors surface at startup naming the option.
2. With the `Folder` transport, send one email locally or in a spec and open the `.eml`: confirm the subject and plain-text alternative, and verify any inline image configured for that template.
3. The event log has `EmailQueued` then `EmailSent` against the `About` id.

## Route near misses

- Events, reactors and projections that call Herald: the `cratis-chronicle-react-to-fact` skill (in `cratis/chronicle`) and the `cratis-chronicle-project-view` skill (in `cratis/chronicle`).
- Invitation tokens, the lobby and acceptance: `cratis-onboarding-runtime` (in `cratis/modeling/screenplay-stage`).
- Erasing personal data: the `cratis-chronicle-protect-personal-data` skill (in `cratis/chronicle`).

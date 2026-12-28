---
name: cratis-showrunner-herald
description: Use when a Cratis .NET application sends its own email (invitations, welcome or notification messages) with Herald, including registering it, writing email templates and manifests, sending, following the delivery facts, reporting bounces or sending through a mail provider. Not for designing invitation and onboarding flows or running Ante (use cratis-onboarding-runtime), declaring onboarding emails in a Screenplay model (use cratis-screenplay-authentication-and-onboarding), or filling mail environment values (use cratis-environments-and-secrets).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-showrunner-herald/SKILL.md -->

# Herald email

## Contents

- What Herald is
- When to use it
- How it behaves
- Default path
- Capability catalog
- Personal data and secrets
- Pitfalls
- Verify
- Route near misses

## What Herald is

Herald sends the email an application needs from template and image files, and records every email as facts in the application's own Chronicle event store. It is a library that runs inside the application's process, with no service, queue or database of its own. Herald is C#-only; other hosts should call the service that owns the email decision rather than porting Herald’s API.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp); only the project's languages are installed.

Names such as the `invitation` kind, `inviter.name` and `Ledger` are illustrative; use the application's own domain language.

## When to use it

- **Herald (default):** the application decides, on a fact or a command, to email a person, and the outcome should be followable in the event log.
- **Folder transport:** development and specs where nothing may leave the machine. Herald writes each email as an `.eml` file and still renders, embeds images and records the facts as in production.
- **Custom transport:** the mail provider is reached through its own API instead of SMTP.
- **Not a hand-written registration:** Stage-rendered onboarding already registers Herald from `onboarding.email.*`. Stage selects folder transport when `CRATIS_MAIL_PICKUP_FOLDER` is nonempty; the CLI sets it for local onboarding without a mail server. Change the model’s templates or environment values; do not add a second registration.

## How it behaves

1. **Send is a gate.** Sending checks the recipient address and renders the email at once, with the templates and images on disk at that moment. An unknown kind, a missing manifest or template, an undeclared value, a missing or blank required value, a refused placeholder, a missing or unsupported image, invalid language syntax, an unsupported selected culture or an invalid address fails the call, and nothing is queued.
2. **Queued, not sent.** On success Herald appends `EmailQueued` against the event source the email is about and returns a new email id. It does not wait for the mail server. Every successful send queues a new email; Herald cannot guarantee exactly-once enqueue.
3. **Background delivery.** Each poll discovers candidates from the materialized `QueuedEmail` sink, which can lag or be rebuilding. For each candidate, the worker checks the event log by event source and email id; it skips missing, settled, not-yet-due or mail whose attempt is already taken. It renders due mail again from current files before handing it to the transport. A failed round is logged and the worker polls again.
4. **Outcomes, all against the same event source:**
   - accepted by the server → `EmailSent`;
   - server unreachable, sign-in refused or timed out → `EmailAttemptFailed` with the next attempt time; the wait starts at the initial delay and doubles up to the maximum delay. A refused sign-in is retried because the configuration can be fixed while the email waits;
   - sender, recipient or message refused for good (an SMTP 550–554 reply) → `EmailFailed` at once;
   - last allowed attempt failed → `EmailFailed` with the number of attempts;
   - the renderer reports `EmailCannotBeRendered` during delivery → `EmailFailed` with the attempts made so far (zero if the transport was never called).
5. **Delivery can repeat.** Every instance that registers Herald runs the worker. Before handing an email to the transport an instance records `EmailAttemptStarted` for that attempt, and only one instance can take each attempt, so concurrent instances do not run the same attempt. Delivery is at-least-once, not exactly-once: a send can succeed and the `EmailSent` recording fail (or the instance stop first), or an attempt can time out and be retried after the attempt timeout, so the recipient can get the same email more than once.
6. **One store, one namespace.** Herald uses the configured event store override if set; otherwise it uses the application’s store, falling back to Chronicle’s client configuration. It uses the configured namespace regardless of the tenant that triggered the send. Read from that resolved store and namespace together, even when the namespace is the default.

## Default path

1. **Prerequisite.** The application is a Chronicle client registered through the Cratis or Chronicle registration, and references the Herald package. Chronicle discovers Herald's events and read model by type discovery of referenced Cratis packages; nothing else is registered. Done when the project builds.
2. **Write the templates.** Create a templates folder holding, per kind, a manifest `{kind}.json` and one `{kind}.{language}.html` per language; see Templates and images in your language reference. Done when every kind has a manifest and a template in the default language.
3. **Register Herald** next to the Cratis registration (the order does not matter) with the templates folder, the sender address and the SMTP host from configuration. If the server requires sign-in, supply credentials from configuration backed by secrets. Leave unrelated options at their defaults. Done when the host starts; a wrong option stops start-up with a message that names it.
4. **Send from a reactor** on the deciding fact; use a command handler instead if there is no deciding fact. Exclude the effect from replay and choose a caller-side duplicate strategy before sending when duplicates matter. Supply kind, event source, recipient and declared values, with dates as ISO 8601. Add the display name and language when known. Done when `EmailQueued` contains the returned email id.
5. **Follow the outcome** by projecting or reacting to `EmailSent` and `EmailFailed` by email id, retaining the event source separately. Done when `EmailSent` for that id appears.

See Register, Send and Follow the outcome in your language reference for the exact calls.

## Capability catalog

Use the project's reference for the exact form of each item.

**Registration**

- Register on the host builder — the default.
- Register on the service collection — when only service registrations are at hand, such as a test host.
- Start-up validation — options are checked when the host starts; each failure names the option to fix.
- Clock — Herald reads time from the host's registered time provider; register a controllable one before Herald in specs that step through retries.

**Options**

- Templates folder — required; must exist.
- Images folder — set only when a template refers to `cid:` images; must exist when set.
- Default language — `en` unless set; tried last if the requested language and its base have no template. Both names are checked for syntax at lookup, but only the selected template’s language is checked as a culture at render.
- Sender address — required origin address.
- Sender name — display name shown beside the address.
- Reply-to address — set only when replies go to another address.
- Brand color — shared `look.brandColor` as `#rrggbb` (`#2563eb` unless set).
- Footer — optional shared text exposed as `look.footer`.
- Transport — SMTP unless set; folder to write `.eml` files instead.
- SMTP host — required for SMTP transport.
- SMTP port — 587 unless set; change to match the mail server.
- SMTP security — require STARTTLS by default; use TLS from the first byte when required by the server, or no encryption only for a trusted local relay. Certificate validation cannot be disabled.
- SMTP user name — set only to sign in.
- SMTP password — supply from secrets when signing in.
- Pickup folder — required for folder transport; created when missing.
- Maximum attempts — positive, defaults to 6; controls when Herald stops retrying.
- Initial retry delay — positive, defaults to 30 seconds; wait after the first failed attempt.
- Maximum retry delay — defaults to 1 hour; cap the wait at no less than the initial delay.
- Attempt timeout — defaults to 5 minutes; an attempt with no outcome after this is delivered again.
- Polling interval — positive, defaults to 5 seconds; shorten in integration specs with real time.
- Namespace — default namespace unless set; all facts use this namespace.
- Event store override — set only to record in a different store from the host’s resolved store.

**Sending**

- Send — kind, the event source id the email is about, recipient address (an address, or `Name <address>` of which only the address is kept) and values by declared name; returns the email id every later fact carries.
- Recipient name — the display name beside the address.
- Language — a culture name such as `en` or `nb-NO`; omit for the default language. Fallback: requested language, then without its region, then the default language.
- Compliance subject — whom the email's personal data belongs to for erasure; omit to use the event source the email is about.
- Rendering failure — inspect the diagnostic for the invalid request, template or image; fix it before retrying. Do not copy raw diagnostics into user-facing status.
- Not-queued failure — the event log refused the append; nothing was queued and no id is returned.
- Report a bounce — append `EmailBounced` with event source, email id, kind and a short application-authored reason; the reason is stored verbatim.
- Render without sending — render a kind in a language with values, with the same rendering checks as sending (not recipient validation), and get the subject, HTML, plain text, images and the language used; nothing is queued and no event store is needed. Use it to check templates in specs.

**Facts and read model**

- `EmailSent` — email id, kind, the language of the template used, attempts.
- `EmailFailed` — email id, kind, the requested language, reason, attempts.
- `EmailBounced` — email id, kind, reason.
- These three are contracts the application projects and reacts to. They have no dedicated recipient or values fields and are not public event types. Consume these contracts as released; use a new generation for incompatible changes to events your application owns (see `cratis-chronicle-evolve-event`).
- `EmailQueued` — Herald's own: email id, kind, requested language, recipient address and name, values, queued time. Address, name and values are personal data.
- `EmailAttemptFailed` — Herald's own: email id, attempt number, reason, next attempt time.
- `EmailAttemptStarted` — Herald's own: email id, attempt number; one instance has taken that attempt.
- Queued-email read model — email id, the event source it is about and queued time, for queued mail without a sent or failed outcome; use it for an operational view, never to decide whether to send.

**Templates and images** (see Templates and images in your language reference)

- Kind — lowercase letters, digits and dashes, starting with a letter or digit; names the manifest and templates.
- Manifest — the values an email accepts, each optional or required; dotted names; reserve `look` for branding. An omitted `values` property declares none; JSON comments and trailing commas are accepted.
- Header — put the subject and any preview on separate lines between two `---` lines.
- `subject` — required; plain text collapsed to one line, with placeholders if needed.
- `preview` — optional; preheader text encoded into a hidden HTML block, with placeholders if needed.
- `{{value}}` — insert a declared or built-in value; HTML-encoded in the body.
- `{{#if value}}…{{/if}}` — include content when the named value is nonempty.
- `{{else}}` — supply the optional content for an empty value inside a conditional.
- `{{date value "format"}}` — format an ISO 8601 date using the selected template’s culture.
- `{{! comment }}` — document the template without rendering text. Do not use other tag forms.
- Styles — rules in a `<style>` element are moved inline at render; media queries stay.
- Plain-text alternative — generated from the HTML.
- Images — PNG, JPEG or GIF from the images folder, referred to as `cid:{file name}` and embedded; SVG and other types are refused.

**Custom transport**

- Own transport — registered before Herald, it replaces both SMTP and the folder; it receives the sender, recipient, optional reply-to, subject, HTML with `cid:` references, plain text and the images (name, media type, bytes) and completes when the message is accepted. Start-up still checks the options of the selected built-in transport, so keep them valid.
- MIME builder — when the provider accepts a raw MIME message, build it exactly as SMTP sends it: text and HTML as alternatives with the images as related inline parts.
- Permanent failure — mark a transport error permanent to record `EmailFailed` immediately; otherwise failures are retried until attempts run out.

**Off-path operations** (see Manual delivery and Lower-level helpers in your language reference)

- Deliver due — run one worker pass in a controlled spec or host; returns the candidate count, not the number sent.
- Deliver one — check and attempt one email by its store, event source and id without sink lookup; does not override due time or settled state. A concurrent worker cannot take the same attempt, but delivery stays at-least-once.
- Retry delay calculation — get the capped wait after a failed attempt for a spec or diagnostic.
- Resolved store name — use the registered resolver to scope diagnostics.
- Client-options resolver — use only outside the host’s registration, where the settings supply the store.
- Template lookup — read the selected manifest and template without rendering, for tooling that needs their metadata.
- Manifest parsing — validate manifest JSON and declarations in isolation for authoring tooling.
- Manifest acceptance — check whether a template value name is declared or a built-in look value; not a check of request values.
- Tag check — validate supported tags and known names in one template part without rendering.
- Image extraction — resolve distinct inline image references from HTML for a template or transport spec.
- Plain-text extraction — generate the text alternative independently when testing external HTML.
- Serialize email values — turn the string map into queued JSON for fixtures.
- Deserialize email values — recover the string map for diagnostics; keep it out of logs.
- Empty email values — use the empty object for fixtures with no values.
- Failure reason formatting — use the delivery formatter only when reproducing delivery diagnostics; it does not sanitize arbitrary payloads.
- SMTP option summary — show host, port and security when diagnosing connectivity without logging credentials.

## Personal data and secrets

- `EmailQueued` holds the address, name and values as personal data, so erasing the compliance subject erases them. That subject is the event source the email is about unless the request names another. A link that works as a credential, such as an invitation token, is stored as long as the event exists: choose the subject before sending real tokens. See `cratis-chronicle-protect-personal-data`.
- Supply the SMTP password from the environment or a secret store; never put it in source, a command, an event, a log or a transcript.
- Bounce reasons are stored verbatim. Use short, application-authored reasons without personal data, credentials or raw provider payloads. Apply the same rule to custom transport exception messages. During delivery Herald uses render and transport exception messages (otherwise the exception type), flattens line breaks, masks only the configured SMTP password and recipient address, and truncates to 300 characters. That limited masking is not a sanitizer.

## Pitfalls

- A new kind without its manifest, or a value the manifest lacks: the send fails before anything is queued.
- Replay exclusion does not protect against retries or redelivery. For a new mail reactor that should ignore history, also start at the tail. When duplicates matter, use a durable caller-side strategy keyed by the deciding fact or logical email intent; see Send in your language reference.
- Treating the returned id as delivered: it means queued; wait for `EmailSent`.
- Deciding to resend from the queued-email read model: it can lag; Herald already retries.
- A remote `https://` image: use `cid:` and the images folder.
- An SVG logo: export a PNG at twice its displayed size.
- Treating several instances as a risk: Herald takes each attempt in the event log; only an instance stopping mid-attempt can repeat a send.
- Expecting tenant namespaces: every fact goes to the one configured namespace.

## Verify

1. The host starts with no Herald option error.
2. With folder transport, send one email in an isolated pickup folder. In the resolved store and configured namespace, match `EmailQueued` and `EmailSent` by the returned email id; only then open its `.eml` and check subject, preview, HTML, text and inline images.
3. If the result is delayed, check the queue sink and then the matching event history for retry timing. For transport failures check the recorded reason and mail settings. For render failures inspect the current manifest, template, values and images; a file change is one possibility, not proof.

## Route near misses

- Reactors and projections around Herald: `cratis-chronicle-react-to-fact` and `cratis-chronicle-project-view`.
- Invitation tokens, the lobby, acceptance and Ante: `cratis-onboarding-runtime`.
- Onboarding emails declared in a Screenplay model: `cratis-screenplay-authentication-and-onboarding`.
- Mail environment values and secrets: `cratis-environments-and-secrets`.
- Erasing personal data: `cratis-chronicle-protect-personal-data`.

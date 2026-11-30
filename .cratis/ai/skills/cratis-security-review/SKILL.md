---
name: cratis-security-review
description: Use when auditing a Cratis application change for authorization, untrusted input, secrets or permanent event-log exposure. Not for a general correctness review (use cratis-code-review).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-security-review/SKILL.md -->

# Cratis security review

Event sourcing changes the shape of a security review. A mistake in an ordinary
application is a bug you fix; a secret written into an append is a fact that
lives in the log forever and cannot be edited out. The event-sourcing section
below is the one that is specific to this stack, and it is the one worth reading
first.

## Packages covered

| Package | Purpose |
| --- | --- |
| `Cratis.Arc.Chronicle` | `[NotAudited]` in `Cratis.Arc.Chronicle.Commands`; the `ARCCHR0009` analyzer |
| `Cratis.Chronicle` | `[PII]`, `[Subject]`, redaction, namespace isolation |
| `Cratis.Chronicle` | `[Encrypted]` in `Cratis.Chronicle.ProtectedValues`; analyzers `CHR0052`, `CHR0053` |
| `Cratis.Arc.Core` | Authorization filters, `CommandResult.Unauthorized` |

Reverify against the owning product repository before asserting a framework
guarantee this file does not already state.

## When to run this review without being asked

In an orchestrated or PR review, always run security as the final review gate.
When working directly, run it before committing whenever the diff **adds or
removes** a line carrying any of: `[Roles]`, `[Authorize]`, `[AllowAnonymous]`, `[ExecuteCommandsAsSystem]`;
`[PII]`, `[Subject]`, `[NotAudited]`; `useIdentity`; or a secret-shaped identifier
(`ConnectionString`, `PrivateKey`, `Bearer`, `Password`, `ApiKey`, `AccessToken`).
Added *or removed* matters: a deleted `[PII]` or `[Roles]` is the change most
worth a second pair of eyes. Match changed lines, not whole files — every slice
contains a `[Command]` and an `[EventType]`, and a trigger that fires on every
commit is a trigger that gets skipped. A name-based list has the same blind spot
as `ARCCHR0009`: a secret with an innocuous property name passes it, so read the
command's properties as well as grepping them.

## Route near misses

- General correctness and maintainability: use `cratis-code-review`.
- Scalability and resource use: use `cratis-performance-review`.
- Implementing request authorization or tenant isolation: use
  `cratis-arc-authorize-request` or `cratis-arc-isolate-tenant` from `cratis/application`.
- Implementing personal-data protection or erasure: use
  `cratis-chronicle-protect-personal-data` from `cratis/application`.

## Review the affected paths

Read [the review checklist](references/review-checklist.md) for event data, authorization, inputs, secrets and frontend exposure. Trace each affected request from its server-side authorization decision to any durable or externally visible copy of its data. For Arc endpoints, also read [Arc boundaries](references/arc-boundaries.md) to check each exposure surface.

## Step 7 — Report

Write the report in this order: **Blockers**, **Suggestions**, **Dismissed (with reason)**
and **Verdict**. Write `None` for empty sections. Include a **Not examined:**
line naming unreviewed surfaces, ranges and checks. For each blocker, give its
evidence, concrete consequence and proposed correction.
Use **Changes requested** for a blocker, **Incomplete** if required evidence is
missing without a blocker, **Approved with suggestions** for non-blocking findings
after required checks, and **Approved** when required checks are complete with no findings.
Keep the security risk label on each finding:

| Risk | Shared classification |
| --- | --- |
| **Critical** | Blockers: exploitable exposure requiring correction before merge |
| **Medium** | Suggestions: conditional exposure; state what makes it non-critical |
| **Low** | Suggestions: defense-in-depth improvement |

If a conditional exposure must be corrected before merge, classify it as Critical
and explain the exploit conditions rather than leaving a blocker under Medium.
A security blocker needs a fix and re-review or an explicit, recorded decision
from the person who owns the risk; never downgrade it to advisory.

## What breaks

- **A finding is a policy preference in framework clothing.** Which roles exist,
  which data is sensitive, and which retention applies are the product's calls,
  not the framework's. State them as policy questions for the owner, not as
  contracts.
- **`[NotAudited]` is used for personal data.** The value stays out of causation
  but is never encrypted and never enrolled in erasure — the opposite of what a
  subject-rights request needs.
- **The review assumes the analyzer covered the secrets.** `ARCCHR0009` matches
  names. A property called `Value` holding an API key passes it silently.
- **A missing check is reported as "verified".** Unknown is not pass. If a
  surface could not be reached, say so as `indeterminate` rather than omitting
  it.

## How it is proven

The build and specifications are green before the report is written; each
finding cites the file and line; and the report states explicitly which
surfaces were and were not examined.

Did any plaintext predate the protection? Check historic records, backups, exports and independently retained copies; marking new writes cannot erase those copies.

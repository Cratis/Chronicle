<!-- cratis-ai-managed: skills/cratis-engineering-decision-record/references/record-format.md -->
# Decision record shapes

## Contents

- Proposal
- Acceptance
- Supersession
- Banners
- Index

## Proposal

These shapes are for repository Markdown, not Direct. Use the configured id
convention or the folder's existing one, and preserve additional local fields.

A complete draft passes the completeness gate before it is opened. `decided` and
`decider` are absent until acceptance.

```markdown
---
id: 0007-number-invoices-per-tenant
title: Number invoices per tenant instead of globally
status: proposed
stage: none
class: contract
reversibility: costly
applies-to:
  - Source/Invoicing/**
---

## Context

What forces the choice now, and what happens if nobody chooses.

## Decision

The choice in one present-tense paragraph.

## Options considered

- **Per-tenant sequences (chosen).** Why, and what it costs.
- **One global sequence.** Not taken: why a reasonable reader would reach for
  it, and why it loses.

## Default if unanswered

What happens if this is never settled, and what that costs.

## Timeline and scope

The horizon it holds to. In scope: ... Out of scope: ...

## Verification

**Done when:** the observable state that means the decision was carried out.

**Verify by:** the specs, command or check whose result shows it.

## Consequences

What this makes easier, what it makes harder, and what it forecloses.
```

## Acceptance

Only after a human made the choice. Add two fields; change nothing else in the
decision text.

```yaml
status: accepted
decided: 2026-04-02
decider: Dana Example
```

When the named person explicitly delegated this verdict, keep the name first:
`decider: Dana Example (delegated to the release session)`.

## Supersession

A whole replacement proposes a new record with `supersedes` set to the old id.
For example, `0012-number-invoices-per-legal-entity` supersedes
`0007-number-invoices-per-tenant`. Keep the old record in force while the new one
is proposed. Once the new one is accepted, update the old front matter and both
index rows, preserving the old body:

```yaml
status: superseded
superseded-by: 0012-number-invoices-per-legal-entity
```

For a separate partial replacement, `0021-retry-exports-for-one-hour` sets
`supersedes: 0016-export-delivery-policy` and states that it replaces only the
retry window, not the requirement to sign delivery requests. After acceptance,
keep `0016` accepted with no `superseded-by` field and add the partial replacement
banner below to its body. The index still shows both records as accepted.

## Banners

Dated banners go inside an accepted record, directly under the front matter,
and never replace the original text.

```markdown
> **2026-05-10 — clarification.** "Tenant" below means the billing tenant, not
> the hosting tenant. The choice itself is unchanged.

> **2026-05-10 — pointer.** Rounding, mentioned below as out of scope, is
> settled by [decision 0009](0009-round-invoice-totals-per-line.md), which does
> not replace this record.
```

In the separate partial replacement, add this banner to the delivery policy:

```markdown
> **2026-06-08 — superseded in part by
> [decision 0021](0021-retry-exports-for-one-hour.md).** The retry window is
> replaced. The requirement to sign delivery requests still binds.
```

## Index

```markdown
| ID | Title | Status | Stage | Decided | Decider |
| --- | --- | --- | --- | --- | --- |
| [0007-number-invoices-per-tenant](0007-number-invoices-per-tenant.md) | Number invoices per tenant instead of globally | Superseded | Implemented | 2026-04-02 | Dana Example |
| [0012-number-invoices-per-legal-entity](0012-number-invoices-per-legal-entity.md) | Number invoices per legal entity | Accepted | None | 2026-06-01 | Dana Example |
```

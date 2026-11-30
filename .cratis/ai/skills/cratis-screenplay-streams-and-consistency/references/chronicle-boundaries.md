<!-- cratis-ai-managed: skills/cratis-screenplay-streams-and-consistency/references/chronicle-boundaries.md -->
# Chronicle boundaries

Read when consistency, tenancy or personal data decides where a boundary falls. These are
target facts; the `.play` model declares only part of them, and binding is not target admission.

## Target facts

Chronicle has CHR0012 (nullable event properties) and CHR0034 (PII on an event-source id).
Chronicle checks claims during append. If the post-commit index update fails and the index becomes pending, governed appends are refused until catch-up; the original append is not rolled back. Check the [constraint and protected-read boundaries](consistency-and-concurrency.md#2-where-a-rule-can-be-enforced) before relying on either.
A strategy-issued scope skips the first-append check by default; explicit narrowed scopes behave differently. See
[First append into a scope](consistency-and-concurrency.md#first-append-into-a-scope).

## Identity, routing and claims
Name four things separately: the event store/namespace, the business event-source identity, any
process streams that route work, and the scope of each invariant. Use source/stream
classification to separate genuinely independent work inside one identity; do not split a
business identity just to reduce contention. Tags classify occurrences; they do not isolate
tenants.

A value constraint protects a claim across sources within its configured scope; an event-type
constraint protects one occurrence per source. List every event that claims, changes or
releases the value, including correction and import paths. Post-commit index maintenance is not crash-atomic.

## State used for decisions
Materialized views may lag. A passive read folds events on demand but does not protect the
interval between reading and appending. A guarded decision read adds that protection for an
admitted projection and key shape (including absence) when the dependency is enrolled in the
same protected commit. Name the actual target mechanism and deployment assumptions; do not
invent guards from sequence numbers, and do not assume joins, reducers, other namespaces or
external services qualify. Plain `reads` and `concurrency` declarations alone do not supply
such runtime protection: keep the invariant and its race outcome as explicit target requirements.

## Tenancy and personal data
A namespace scopes event positions, claims, observer progress and encryption keys. State
whether uniqueness and completion are per tenant or genuinely cross-tenant.

Decide the data subject before the event/view shape: one person per event or
read-model instance, not necessarily the stream's identity. Trailing event `subject` is report-only lineage (PLAY0270), not runtime propagation or C# `[Subject]`. Without an explicit runtime subject, Chronicle defaults to the event source. For implementation, use `cratis-chronicle-protect-personal-data` (in `cratis/chronicle`). An explicit
`subject` prevents binding an event carrying PII or a subject-scoped secret. Read-model
marks remain unsupported. Use bare `pii` for personal
values and `secret` for operational secrets on concepts, never on identities or
subjects. Current PLAY0515 is a source error, including destinations, stream-id
parts and nested route sources (Chronicle CHR0034/0052 likewise reject protected
source ids). Use a surrogate identity and protected payload. Bearer tokens, magic links and
signed URLs are never facts; record a keyed hash or a reference.

Redaction (payload replacement keeping the sequence slot) and crypto-erasure serve compliance
only; they are asynchronous, namespace-local and do not erase external copies. Model erasure as
an owned workflow, not as a flag or a claim that history is undeletable. Domain correction is a
new fact.

<!-- cratis-ai-managed: skills/cratis-screenplay-streams-and-consistency/references/evolution.md -->
# Event evolution

## Contents

- Classify the change
- Stored event names
- Enum identities are stored contracts
- Compatibility scenarios (write before editing)
- Identity rules
- Identity owner
- Generations, pins and storedName diagnostics
- Enum member numbers

Stored facts outlive the code and the model that wrote them. Plan a change by asking what
happens to facts already stored, to every reader of the event, and to the deployment window
when old and new code run side by side. The best evolution is the one you avoid: short
lifecycles and events that record what the business decided (not table rows) change less.

## Classify the change

**Release baseline:** commit `.screenplay/release-baseline.json`,
written by explicit `screenplay baseline admit <root> --release <label>` in the release
job; gate later edits with `screenplay baseline check <root>`. Without a baseline,
current-property edits still require exactly one of `newGeneration` or
`eventNeverPersisted`; unadmitted revisions default to in-place edits; admitted
revisions accept only explicit `newGeneration`. Never hand-edit the sidecar except
a reviewed correction. The baseline freezes resolved shared schemas too, not just
event declaration text. For identity-aware workspace edits use `cratis-screenplay-edit-workspace`.

Edit class depends on whether the event is **persisted** (facts may be stored: the model was
accepted, deployed or rendered into a running system; ask when unsure). Changing an
unpersisted event's members is an ordinary text edit when no `.screenplay/identities.json` exists; with it, adding or removing event properties changes catalog addresses and goes through MCP. Any change to a
persisted event's contract (new generation, property added, removed or retyped, meaning) is
**contract evolution**, an identity-affecting change. Write the
compatibility scenarios below first; the identity owner then applies the change (see
*Identity owner*). The table assumes a persisted event.

| Change | Old facts still mean the same? | Screenplay action | Edit class |
|---|---|---|---|
| add a property with a business-defined value for old facts | yes | new `generation N+1`, every generation declared in full in the same slice; record the default and its reason for old facts in slice `documentation` | contract evolution |
| add a property with no sensible old value | the old fact lacks information | usually a **new event** for the new situation, or a separate fact recording the extra information | review with the expert |
| remove a property | yes, if no reader needs it | new generation without it; every reference fails with PLAY0273 until removed | contract evolution, check readers |
| change meaning (same name, different business fact) | **no** | **new event** with its own name; old event stays for history | identity: add, not rename |
| rename (same meaning) | yes | identity-aware rename by the identity owner; `id "OldName"` carries the old stored name; the target must admit it explicitly | identity-affecting |
| split one event into two / merge two | depends | new events from now on; never rewrite history; projections read both old and new | identity-affecting |
| rename a constraint | n/a | starts an empty index: values claimed before are unprotected. Ask first | identity-affecting |

## Stored event names

A rename that keeps the same business fact and must read old stored events pins
its old stored name: `event NewName` with `id "OldName"`. Screenplay
carries a differing pin as `storedName` on the current event contract. All generations share that effective stored name (pin, otherwise name);
it does not replace or rehash the catalog's portable `EventContractId`.

Pins must be event-name identifiers: ASCII letter or underscore first, then word
characters, nonempty and without surrounding whitespace. Invalid pins, different
effective names across generations and duplicate stored names across the application
refuse binding with **PLAY0472**. An equal-name pin is a no-op: no `storedName`, no
change to the executable model. Remove equal-name pins (PLAY0471).

Consumers must preserve `storedName` or refuse the model. The MCP proposal and review `eventPinWarnings` field remains an empty compatibility array; inspect diagnostics, `eventRename`, the effective stored name and release-baseline impact, because an empty array is not storage proof.
Check the rendered event type against the stored name. Do not promise storage compatibility or remove the pin to make rendering pass.
A passing reference specification is not a stored-history test: reference facts
still use contract/display names. If a previous deployment stored events under
the new name, switching the stored type needs a reviewed baseline correction or
data migration, not a silent re-render.

Sources and streams can also pin their stored names. Stream `All` remains reserved.

A test for "generation or new event": a new version must be convertible from the old one
without inventing facts. If it is not, it is a different event.

## Enum identities are stored contracts

Unnumbered enums use zero-based declaration positions: a reorder or insertion can
reinterpret stored numbers. Before reordering or removing members, pin each to its
**existing stored number**, not its new position. `propose-number-enum-members`
pins an unnumbered enum to current positions; use it before changing order, only
when those positions match storage. Never renumber or reuse a published member's
number. Removing a member still needs replay and mixed-reader compatibility decisions.

Numbered members may have sparse or negative unique int32 values, all or none per
enum. Keep the pins and check that the rendered enum preserves them.
Short-lived input/view-only enums may remain positional. Use opt-in
`--check enum-pinning` (PLAY0671) to find unnumbered enums used by event properties.

## Compatibility scenarios (write before editing)
For each changed event, answer in the slice `documentation` or `STATE.md`:
1. **Replay**: does every projection still build from generation 1 facts? Which value do old
   facts give the new property (default, absent, derived)?
2. **Readers**: which projections, reactions, constraints, specifications and other modules
   (imports) reference this event? Each needs a decision.
3. **Mixed deployment**: can old code read new facts during rollout? If not, order the rollout
   (readers first) or use a new event.
4. **Constraints**: does a constrained property change type, casing or meaning? A changed
   meaning under the same constraint name corrupts uniqueness.
5. **Migration**: Screenplay does not express migrations or upcasters. Chronicle's route is
   event-type migrations between consecutive generations (defaults, renames, split/combine of
   properties, value maps); a migration maps one event to one event and never splits a fact into
   several. A target without migration support must reject an evolved contract. Record who
   writes the migration and test replay of old-generation facts; disposable greenfield data
   needs none.
6. **Specifications**: `given` facts use the current shape only (a historical shape is
   PLAY0449). Old-shape behavior is checked in the target, not in `.play` specs.

## Identity rules
- Generations of one event live in one slice; a same-named event in another slice is a
  different contract, not a generation (and ambiguous to the binder).
- Leave `id` absent on new events. On a typed rename, if any revision is admitted, retain the effective stored name across every generation; `eventNeverPersisted` is refused. If the baseline is readable and no revision is admitted, the rename does not insert a pin. Without a baseline, the rename inserts a pin by default unless `eventNeverPersisted` is supplied; use that flag only with storage evidence.
- An existing differing pin normally stays; if the new name equals that pin, no pin is needed to preserve the stored name. Inspect `eventRename.mutability`, `pinAdded` and the actual effective stored name (pin or declaration name) in the proposal before apply. Admission evidence is not a search of deployed stores.
- Every rename, move or removal of an event, constraint, command, read model, slice, feature
  or module is identity-affecting and is done by the identity owner.

## Identity owner
The owning session, or an agent explicitly assigned the rename, applies identity changes with `cratis-screenplay-edit-workspace`. A subagent without MCP returns the catalog-changing request to the owner; never leave a requested change silently unapplied.
- Stage refuses evolved events and their dependent scope with `STAGE-ESM-026`; its runtime also refuses evolved events. Those events are gap-fill. Use the `cratis-chronicle-evolve-event` skill for hand-written migrations.

Complete compiled example: `evolution-example.md` (generation, rename pin, meaning change).

## Generations, pins and storedName diagnostics

An event property cannot declare `identifier` (PLAY0019). If PLAY0469 flags a duplicated source ID in possibly stored payload, draft a removal in a new generation rather than editing the stored declaration.

- Generations are declared in full, numbered 1..N without gaps, in the same slice
  (PLAY0446-0448). Referencing a removed property is PLAY0273; a `given` needing a previous-generation
  shape is PLAY0449. An `id` pin equal to the event's current name is PLAY0471 (information).
  Differing pins carry `storedName`;
  equal-name pins are no-ops. Pins are event-name identifiers, shared by all
  generations and unique application-wide (PLAY0472). Consumers must preserve `storedName`. See [stored event names](#stored-event-names).

## Enum member numbers

   Pin persisted/public enum member numbers before reordering or removing
   members; never renumber or reuse a published number. Verify the rendered numbers before deployment.

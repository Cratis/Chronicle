<!-- cratis-ai-managed: skills/cratis-chronicle-protect-decision/references/csharp.md -->
# Reserve a seat only while capacity remains

- [`csharp-decision.md`](csharp-decision.md) — read when writing the guarded command: the capacity rule, which read guards the append, where the lookup key comes from, and the last-resort manual read.
- [`csharp-decision-scope.md`](csharp-decision-scope.md) — read when choosing the scope that guards the append, ruling over raw events, or validating outside On.
- [`csharp-decision-wiring.md`](csharp-decision-wiring.md) — read when a guarded command fails or is wired wrong.

## Related skills

- Validate command input (`cratis-arc-validate-command` skill in `cratis/arc/csharp`)
- Reserve a unique value (`cratis-chronicle-constrain-append`)

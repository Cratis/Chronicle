<!-- cratis-ai-managed: skills/cratis-screenplay-recover-intent/references/scope.md -->
# Scope a focused extraction

Use a scope statement when the owner wants some areas of an application recovered, not all of it. Write it in the work folder before the evidence ledger, and repeat it at the top of the plausibility or fidelity report.

## The scope statement

- **In scope:** name each area as the module and feature the candidate will use, with the evidence that defines it: the screens, journeys or document sections, each with its locator.
- **Out of scope:** name each excluded area the same way, with its locator and who excluded it. An area the evidence never shows is outside coverage, not out of scope.
- **Boundary:** the declarations pulled in only because an in-scope area depends on them (below).

## Out-of-scope areas

List every out-of-scope feature in the feature inventory with its locator and the status *out of scope*. Do not model it: no slices, screens, storyline steps or question notes. One ledger row per area naming its locator is enough; skip the claims inside it.

## Minimal dependency closure

For each in-scope slice, follow what it needs: the events its projections read, the read models its commands read, the screens its actions navigate to and the policies it names. When the owner of one of those sits outside the scope:

1. Pull in the least that lets the in-scope slice compile and its displayed values trace upstream, usually the event and the command that produces it. Leave out the boundary's rules, validation, screens and storyline steps.
2. Put boundary declarations in their own feature, and start each `description` with `Boundary:`, naming the in-scope slice that needs it and saying it was not recovered.
3. Gate the in-scope areas with `screenplay <root> --scope <Module.Feature> --check all --warnaserror`, once per in-scope feature. A boundary command nothing issues reports `PLAY0533` outside the reported set; that does not fail the scoped gate, and adding a screen to silence it would widen the scope.
4. When a boundary turns out to carry a rule an in-scope journey depends on, widen the scope in the statement and recover that area properly. Never grow a boundary silently.

## Score the in-scope areas only

Score plausibility, fidelity or the [ground-truth benchmark](ground-truth-benchmark.md) on in-scope journeys, rules and screens only: the denominators count in-scope ground truth, not the whole application. Boundary and out-of-scope declarations never count as a pass or a fail; report them as *outside coverage*, next to the score.

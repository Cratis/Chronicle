<!-- cratis-ai-managed: skills/cratis-modeling-trace-existing-behavior/references/resuming-a-trace.md -->
# Resume an evidence trace

At each pass, record per feature or journey the code revision, whether uncommitted input was included (and a digest of that input), the baseline model revision and each evidence locator. Record the inspected inputs' digest if the revision alone cannot identify them. Compare the recorded revision with the new one only if history and input identity are trustworthy.

- Diff from that watermark and follow affected callers, producers and consumers beyond the changed files. A moved, renamed or deleted locator is stale even if the content seems identical: re-verify it before carrying forward its finding.
- When attribution matters, a net addition can hide a later edit. Compare the delivered revision with the later change before saying a refusal never shipped; if the delivery point is unknown, leave attribution open.
- Preserve consequential name differences with their locator: legacy `Activated` might mean “registration accepted”; keep that mapping provisional until the owner confirms it.
- If history was rewritten, either input tree is dirty, or the watermark can't be recovered, fully retrace affected journeys. If their boundary is uncertain, retrace the whole scoped feature.
- Close the pass with a loss table: item and evidence, class, owner or next check. Distinguish **not examined**, **not observed**, **not expressible** (model limit or generator diagnostic), and **awaiting owner decision**. Record discarded or regenerated draft files and any generated-file cleanup still pending. Do not clean another owner's files.

## Findings on a later pass against an accepted model

When the later pass compares the code with an accepted model, the recorded revision is the baseline and these rules decide what is a finding:

- **Only changes since the baseline count.** A difference that already existed at the recorded revision belongs to the earlier pass's table; carry it forward from there. Report it again only if a change since then touched it.
- **Sort the changed files before comparing.** Entry points, handlers, stored shapes, projections, queries, validation, screens and tests can change behavior. So can a dependency update, a build or runtime configuration change and a regenerated file: follow each to the behavior it reaches before you set it aside. Exclude a change only when you verified it has no behavioral effect, such as formatting or a comment; list those once as not relevant, with the check you made, never as findings. One change can mix both; drop its noise and keep its behavior.
- **One difference is one finding.** A field renamed in the request contract, the handler, the stored shape, the projection and the screen is one finding that lists that chain, recorded at the element where it starts.
- **A change that moves the code toward the model is not a finding.** A fix that finally implements a modeled refusal makes that comparison **matched**; mention it in the summary at most.
- **A finding does not choose the fix.** State what the model says, what the code now does and the change that introduced it, then let the model owner decide which side changes. Say so when the change looks accidental (a misspelled name, a leftover debugging path, a disabled test), because that is evidence for restoring the code.
- **A proposed model change lists every screen it touches.** When the owner decides the model should change, follow the changed command, event or read-model property with `screenplay lineage` and name each screen that shows or submits it in the same finding. Those screens change in place; never propose a new screen beside an outdated one.
- **Move the baseline only when every finding is decided.** Record each finding as applied to the model, returned to the code or declined. A declined finding is accepted as it stands, so the next pass does not report it. While any finding is undecided, keep the old recorded revision so the same changes come up again.

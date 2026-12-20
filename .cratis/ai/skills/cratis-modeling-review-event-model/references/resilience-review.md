<!-- cratis-ai-managed: skills/cratis-modeling-review-event-model/references/resilience-review.md -->
# Review business resilience without editing

A resilience review asks what is left of the model when its surroundings change, and which parts turn out to depend on the same thing. It predicts nothing and is not a risk list: the value comes from stressors that arrive from many directions. It is read-only; a proposal is not an edit. Names are illustrative: a training provider registers attendees, enrolls them on courses and sends a welcome email.

## Method

1. **Pin the accepted model revision.** Done when the revision is written at the top of the report.
2. **List stressors with the owner.** A stressor is anything that can happen to the business or its environment: technical, legal, market, people, nature. Take at least five from outside the model, far-fetched ones included: a provider outage, a new law, the company is acquired, a key person leaves, the main customer fails. Add stressors from the business itself: a changed policy, a missing actor, a changed tenant entitlement or package. Word each as a business person would say it, with no field names or technical mechanics. Done when the list has at least five external stressors and no two share an obvious cause.
3. **Describe the residue of each stressor.** The residue is what is left after the stressor hits: which slices still work, which recorded facts survive, which views stop or go stale, who is not told. One plain sentence each, naming slices and views, not fields. A residue is observed, not designed: the fix is not the residue. "Enrollments still come in, but nobody is welcomed until the mail provider returns" is a residue; "queue the welcome" is a fix.
4. **Let the owner mark each residue** accept, investigate or propose a change. Whether a residue is acceptable is a business decision. Done when every residue has a disposition.
5. **Build the incidence matrix** for the residues not accepted: stressors as rows; affected slices, views and notified parties as columns; a mark at each intersection where the stressor hits. For each mark record what still works, what stops or goes stale and who misses notice. Take every hit from the pinned model, never from a guess.
6. **Name the clusters.** Columns hit by the same stressors are coupled in a way the model does not show. Name the shared cause of each cluster: one outside system, one role, one clock. Columns with the most hits are the hotspots. Similar symptoms do not establish a common cause: if both a directory outage and lost permission stop the lookup, check that both actually reach it. A cluster that crosses module boundaries is evidence for `cratis-screenplay-streams-and-consistency` (profile `cratis/screenplay`).
7. **Propose a redesign for one cluster at a time,** the one the owner selects. Propose new slices beside the accepted ones; recorded facts and accepted slices stay as they are. State the new predicted residue for every stressor that hit the cluster, and check that the proposal does not depend on the cluster's shared cause: does the fallback still need the lookup that failed? Compare only the affected intersections against the baseline, and mark predicted recoveries and remaining losses as predictions.
8. **Check with fresh stressors.** Add stressors not used before and report how many residues are acceptable before and after the proposal. Stop when new stressors stop hitting columns that were not hit before, or when every residue is acceptable to the owner.

## Typical proposals

Each is a recommendation that names the owning skill; none is made here.

| Cluster cause | Proposal | Owning skill (profile `cratis/screenplay`) |
| --- | --- | --- |
| An outside system is read live | Record what the outside system reports as the application's own facts, so slices work from the last known facts | `cratis-screenplay-model-translation` |
| Work cannot finish while something is down | A to-do list view of the open work, and a reaction that completes each item when it can | `cratis-screenplay-model-automation` |
| A reply or deadline may never come | A scheduled reaction that records the lapse as a fact, so the open item closes with a stated outcome | `cratis-screenplay-model-automation` |
| One role is the only way in | A second role or entry path for the same command | `cratis-modeling-design-event-model` |
| A part must be switched off for some tenants or during an incident | An availability gate on that part | `cratis-screenplay-availability` |

## Return

Return the stressor list with residues and dispositions, the matrix with its clusters and hotspots, and the proposals with their predicted residues, all against the pinned revision.

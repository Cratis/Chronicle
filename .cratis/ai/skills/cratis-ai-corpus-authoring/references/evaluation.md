<!-- cratis-ai-managed: skills/cratis-ai-corpus-authoring/references/evaluation.md -->
# Evaluate only when the change is big

## When to evaluate

Most changes need only the static gate; report behavior as unverified. A big change (a new skill family, a rewrite or a changed default) needs a held-out set as evidence. Have someone who is not editing the skill write the held-out set from product source, seal it before editing, and never tune on it: once its misses influence a rewrite it is no longer held out. Model runs cost money, so run them only for such a change or on request, never in CI.

Write each task for an unseen domain, with inputs and observable outcomes rather than the steps in the reference, hiding skill names and phrases copied from descriptions. Score whether the intended install gets the capability and an unrelated install stays unchanged, not whether the answer uses a particular heading. Include a consequential failure, such as a filtered install that silently loses a capability, and assert that the answer detects and prevents it. Use one independently checkable assertion per decision, check required API shapes against released source and accept equivalent valid forms. Add must-not-have assertions for shared fictional example names and version numbers. State the denominator and any safety-critical failures separately so a high average cannot hide a bad default.

For a routing change, include requests that should select the skill, near misses that name the sibling that should win, and an unrelated control that selects no Cratis skill. Validate that expected routes exist in the install; an unknown target is an invalid case, not a routing miss.

## Optional case files

Development cases are optional, with no minimum count; use them to tune and to compare against a clean no-skill baseline. A case file names its skill: `{skill, queries:[{query, shouldTrigger, sibling?}]}` for routing in `trigger.json` and `{skill_name, evals:[{id, name, prompt, expected_output, assertions}]}` for output in `evals.json`. Keep them in the corpus repository's evaluation inputs, in a directory named for the skill; verification flags a case file that names a missing skill and never grades one.

## Compare frozen installs

When a comparison is required or requested, freeze two isolated arms: final candidate installed normally and clean control without the target skill. For a requested replacement claim, separately compare candidate with the frozen previous corpus. Hold sibling skills, harness, model, permissions and settings constant. Start each task in fresh context; install normally and do not preload the answer for routing. Record the selected skill separately from the generated result. Keep results and transcripts untracked, in an ignored scratch directory, and summarize them for reviewers rather than in the skill.

For a replicated held-out comparison, repeat the paired trial three times within the approved budget. Blind the grader to arm and rotate presentation order. Map labels such as “Candidate A” and “A” to the same expected slot; reject duplicates, missing grades, unknown labels and incomplete denominators before aggregating. Journal completed trials so a timeout resumes missing calls rather than selecting favorable reruns.

## Interpret and report

Compare per-assertion and routing pass rates against contemporaneous controls. Triage misses as assertion defect, guidance defect or both, with source evidence. Never patch guidance to satisfy a false assertion. Regrade all arms after rubric repairs. After content changes use fresh held-out cases for the reported comparison, including a new baseline, not just previously failing tasks. Say explicitly if code was graded as text rather than executed. Report sanitized counts, variance across runs and failure classes; absent model runs mean unverified behavior, not a pass.

<!-- cratis-ai-managed: skills/cratis-engineering-effect-boundaries/references/failure-archetypes.md -->
# Failure archetypes at effect boundaries

Use the matching row to choose a failure injection. Assert the result at the
boundary, not just a later symptom. Keep the positive case as well so an
operation that always fails cannot pass the specification.

| Boundary | Choose this probe when | Required observation |
| --- | --- | --- |
| Publication | A remote write can conflict or fail after another step succeeds | Inject a conflict or rejection; success requires independently verified publication. Otherwise report failure or the exact incomplete state. |
| Generator | Some expected outputs can be skipped | Omit or reject one input; reconcile expected and generated artifacts and surface the missing output. An empty input selection cannot prove generation worked. |
| Renderer | A fallback can omit or substitute content | Trigger the fallback; assert the caller gets either failure or a typed degraded outcome distinguishing it from complete output. |
| Host startup | A dependency or hosted service can fail to start | Make startup throw; assert the host does not report ready. Verify readiness after a clean start as a separate case. |
| Storage | Multiple implementations expose the same operation | Run the same constraint specification against every provider. A provider that cannot honor the operation must fail explicitly, not return an empty success. |
| Fan-out | Some writes can succeed while others fail or time out | Fail one target and lose the outcome of another; preserve target identity and distinguish attempted, successful, failed, and indeterminate counts in the result. |

An optional output is not a partial failure when the contract calls it optional
and the caller can observe its absence. Do not quietly reclassify an expected
output as optional to make a failing check pass.

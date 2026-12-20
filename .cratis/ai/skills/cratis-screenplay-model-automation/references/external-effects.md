<!-- cratis-ai-managed: skills/cratis-screenplay-model-automation/references/external-effects.md -->
# What if the provider acted but the reply was lost?

Follow one welcome request across the boundary. Suppose the mail service accepted it, then the worker crashed before recording delivery. A constraint can prevent a second request fact without preventing a second email. Redelivering a fact successfully in a specification does not prove a real provider deduplicates deliveries.

Choose the ability's effect class from the provider's contract, not the desired retry policy:

| Class | After a timeout with unknown outcome |
| --- | --- |
| `safe` | Retry a read with no external effect. Do not classify “send” as safe because most calls succeed. |
| `idempotent` | Retry with **the same key**. Name the provider, the logical request the key identifies and how the worker recovers it after restart. A fresh attempt ID defeats the guarantee. |
| `once` (default) | Stop for reconciliation. Look up the original request with the provider before deciding whether another attempt is authorized. Do not convert “no reply” to “not sent”. |

Retries follow the effect class. A `once` ability is never retried after an attempt that may have reached the system: the invocation stops for operator reconciliation instead of taking `failed`, so `attempts` above one is warning PLAY1015. An attempt that certainly did not reach the system is retried, even for `once`. For a `once` ability, `failed` therefore means the call certainly did not reach the system or an operator recorded `failed`; do not route it to reconciliation. Change the class only when the provider really deduplicates.

What the compiler checks at an invocation:

- The system and ability exist (PLAY1001). Each declared input is mapped exactly once with a compatible type: unmapped is PLAY1003, unknown or duplicate is PLAY1004, incompatible is PLAY1005.
- A branch or outlet names a declared outcome (PLAY1002) and appears only once (PLAY1006). One that can never be taken, such as `expired` on an ability that does not answer later, is PLAY1007.
- `$result`, `$outcome` or `$failure` read outside its matching branch is PLAY1008.
- `attempts` above one on a `once` ability is warning PLAY1015.
- An `answers later` ability invoked from a reaction is PLAY1010, and from a state machine PLAY1011.

Separate what came back from what happened. A returned value feeds a successful continuation. A declared domain outcome such as no pickup capacity is an answer, not a connection failure. A failed invocation follows its failure path. Assert the branch and the resulting fact separately. A scripted answer proves the model handles that answer, not that it contacted the system. Test the real delivery contract in an authorized integration environment, including interruption after acceptance and before local confirmation.

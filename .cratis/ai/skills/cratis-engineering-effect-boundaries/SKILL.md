---
name: cratis-engineering-effect-boundaries
description: Use when publication, persistence, generation or propagation might report success after a partial failure. Not for grouping recurring regressions (use cratis-engineering-regression-cluster).
license: LICENSE
---
<!-- cratis-ai-managed: skills/cratis-engineering-effect-boundaries/SKILL.md -->

# Effect boundaries fail loudly

An **effect boundary** is the point where work leaves the process and becomes
something other people observe: a package published, a row written, a file
generated, content propagated to other repositories, a release cut.

The contract:

> On an effect boundary, **partial success is failure.** No catch-and-continue,
> no defaulting to success on an unknown outcome. A degraded operation must fail
> the operation, surface the delta, or emit an explicit degraded-mode signal.

Read [failure archetypes](references/failure-archetypes.md) when diagnosing a
publication, generator, renderer, startup, storage, or fan-out failure.

## When you need this

- You are writing or reviewing a `catch` around an operation with an effect —
  publish, write, generate, copy, notify, tag, release.
- An operation processes a set and some members can fail independently: a
  fan-out, a batch, a matrix, a per-file generator.
- A call returns an outcome you did not model: an unexpected status code, a
  null, an empty result, a timeout.
- Two implementations of one interface exist and only one of them really
  enforces the behavior — an in-memory or SQL sibling of a real store.
- A host, container, or long-running process can reach a "started" state while
  the thing it started has already thrown.

## When you do not

- **Pure computation with no effect.** A parser that returns a partial tree for
  a caller that inspects it is not an effect boundary.
- **A retry that will still report the final outcome truthfully.** Retrying is
  not swallowing; reporting success after the retries also failed is.
- **A genuinely optional enrichment whose absence is stated in the result.** An
  optional cache warm that records `cache: skipped` is a degraded-mode signal,
  which is exactly what this contract asks for.
- **Style, naming, or structure questions.** Those belong to the C# and
  TypeScript conventions.
- **Deciding whether an operation should exist at all.** That is a product or
  scope ruling, not an error-handling one.

## Steps

1. **Name the boundary before you write the handler.** Say out loud what leaves
   the process: which package, which rows, which files, which repositories.
   If nothing leaves, this contract does not apply and you can stop here.
2. **Enumerate the outcomes the call can produce, including the ones you did not
   design for.** An unexpected status code, an empty response, and a timeout are
   outcomes. A handler that maps everything it did not enumerate onto success is
   the defect.
3. **Choose one of the three permitted responses to a degraded outcome, and say
   which one you chose.** Fail the operation; or complete and surface the delta
   in the result; or emit an explicit degraded-mode signal the caller must
   handle. Anything else is catch-and-continue.
4. **Make partial fan-out visible in the aggregate, not just in the log.** Count
   attempted, succeeded, and failed, and put all three in the returned result
   and the summary line. "29 of 36 succeeded" and "36 of 36 succeeded" must not
   produce the same output.
5. **Refuse to convert an unknown into a pass.** An outcome the code could not
   classify is `indeterminate`. Report it as its own state; never roll it up
   into the success count.
6. **Check the sibling implementations of the same interface.** When a real
   store enforces a constraint, its siblings must match its behavior or throw
   when the operation is unsupported. Never stub an operation with a successful
   completion or empty result; that can make the caller's specs pass vacuously.
7. **Make the process state follow the work.** If startup threw, the host is not
   `Running`. A liveness or readiness state that survives a failed start is a
   lie the orchestrator will believe.
8. **Plant the failure and watch it surface.** Force the degraded outcome —
   inject the status code, delete an input, fail one fan-out member — and
   confirm the operation fails, the delta appears, or the degraded signal fires.
   A boundary whose failure path was never executed is not known to have one.

## How it is proven

- **The failure path was executed.** Name the planted defect and the observed
  result: the injected status code, the removed input, the failed fan-out
  member — and what the operation did in response.
- **Counts appear on success.** The clean run reports how many subjects it
  attempted and how many succeeded. A bare "OK" cannot be distinguished from a
  run over an empty set.
- **Exit codes carry the verdict.** Propagate the wrapped command’s status. For a
  new verifier, distinguish clean, findings, and could not run; document the
  codes. A pipeline must not hide a failed stage.
- **The degraded signal is asserted, not just emitted.** A specification reads
  the delta or the degraded-mode field and fails when it is absent.
- **Sibling implementations are covered by the same specification.** The test
  that proves the constraint runs against every implementation of the interface,
  not only the one that enforces it.

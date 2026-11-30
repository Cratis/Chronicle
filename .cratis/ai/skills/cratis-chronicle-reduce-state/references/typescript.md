<!-- cratis-ai-managed: skills/cratis-chronicle-reduce-state/references/typescript.md -->
# Bind the Node reducer class

Use `@reducer(undefined, undefined, Balance)` on the reducer class. The third argument binds the output type; the first two positions use the inferred observer ID and sequence. Name the method `creditPosted` for `CreditPosted`, or bind it explicitly with `@handles(CreditPosted)`. It receives the event, current state and optional context. Return the next model: for example, use `(current?.total ?? 0) + event.amount`. Use the class decorator, not a `@reduces` method decorator; no such export is provided.

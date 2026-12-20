---
applyTo: "**/for_*/**/*.ts, **/when_*/**/*.ts, **/for_*/**/*.tsx, **/when_*/**/*.tsx"
paths:
  - "**/for_*/**/*.ts"
  - "**/when_*/**/*.ts"
  - "**/for_*/**/*.tsx"
  - "**/when_*/**/*.tsx"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/specs.typescript.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# TypeScript specs

- Follow the adjacent specs' runner, assertion API, file extension and fixtures, and never convert between `expect` and `.should`: a second style splits the suite.
- Import `given` from where adjacent specs do; helpers differ in what they pass to the context constructor. `given(Context, ...)` builds one context shared by every `it` in the `describe`: act in `beforeEach`, reset any state the action accumulates, and keep each `it` ("should …") to one read-only assertion.
- Compare JSON by parsing both sides and using deep equality, never string equality: key order is insertion order.
- Stub only the collaborator boundary, assert the arguments it received, and restore stubs after each case (`afterEach(() => sinon.restore())` or the runner's equivalent) so they never leak into the next.
- `when_*` may be a file or a directory; match the runner's include patterns and confirm a focused run reports a nonzero case count.
- In `ChronicleKernelScenario`, await seeding and check execution success before reading a projected row: writes wait for affected observers, but `shouldHaveReadModel` reads once. Keep the command tenant at `Default`; seed and read stay there even if the command context changes.

Mechanisms: `cratis-specifications-test-typescript-behavior` for direct calls; `cratis-arc-testing-typescript` for the Arc Node pipeline; `cratis-specifications-exercise-backend` for Chronicle-specific proofs, including kernel delivery. Use `cratis-specifications-test-application-ui` for React screen decisions and `cratis-specifications-observe-ui` for browser-visible behavior.

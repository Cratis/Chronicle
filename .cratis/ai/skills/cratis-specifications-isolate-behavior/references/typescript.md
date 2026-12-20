<!-- cratis-ai-managed: skills/cratis-specifications-isolate-behavior/references/typescript.md -->
# Direct specifications in TypeScript

## Not supported in this SDK

- Cratis Specifications: the specification base, named lifecycle phases, its assertions, analyzers, native runner and shared resources exist only for C#. Write the spec with the test runner, assertion style and `given` helper the adjacent specs already use, keeping the `for_<Subject>/when_<behavior>` folders and one `should` case per outcome. Then use the skill that matches the subject:
  - Logic called directly in its package's own test project, such as a calculation, a parser, a view model built with fakes or an Arc command's `handle()` decision: `cratis-specifications-test-typescript-behavior`.
  - An Arc Node server's command or query pipeline: `cratis-arc-testing-typescript`.
  - A mounted Arc React screen: `cratis-specifications-test-application-ui`.
- Build-time specification checks: no analyzer exists; the `specs.typescript` rule, when installed, holds the conventions.

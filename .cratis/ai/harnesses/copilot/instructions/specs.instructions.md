---
applyTo: "**/for_*/**/*.*, **/when_*/**/*.*"
paths:
  - "**/for_*/**/*.*"
  - "**/when_*/**/*.*"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/specs.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# How to Write Specs

[Criticality tiers](./criticality-tiers.instructions.md) determine when specs are required.
The conventions below govern writing specs, not whether every change needs them.

We call automated tests **specs** (specifications), not tests. This is deliberate — specs are executable documentation that describe what the system *does*, written in the language of the domain. A new developer should be able to read the spec folder structure like a table of contents and understand the system's behavior without opening a single source file.

This philosophy comes from Specification by Example and BDD (Behavior Driven Development). The goal is human-readable, navigable specifications that double as a living contract.

## Core Philosophy

- **Specify behaviors, not implementations.** Verify the contract with callers. If the implementation changes but the contract holds, specs should still pass. When they don't, the spec was testing the wrong thing.
- **Specify distinct caller-visible promises and consequential failures, not methods.** Extend or parameterize a spec when setup and contract are shared. A new method, adapter, or input value alone does not require a spec file.
- **Specs are documentation first.** The folder tree, class names, and `should_` assertions form a specification anyone can read. Optimize for readability over DRY. A little repetition in setup is fine if it makes the spec self-contained and clear.
- **Do not test logging** — ordinary diagnostic messages are too fragile. This never overrides audit or redaction checks. Don't test simple delegation or trivial getters either. The cost of maintaining these specs exceeds the value they provide.

## Design for removal

A vertical slice is the unit of deletion. From the event model, start with one
Given/When/Then boundary spec per command outcome and per view. This is a starting
point, not a cap. Do not assert prose, file layout, or third-party markup. Mock only
costly, dangerous, or nondeterministic boundaries.

Before deleting a slice, check dependencies. Delete its private implementation
and specs with it only after that check. Keep event types, upcasters and historical
readers, replay fixtures, audit and redaction checks, and durable contract tests.

## Folder & File Structure

Specs mirror the source structure and read like a sentence when you trace the path: `for_Changeset / when_adding_changes / and_there_are_differences`. This is not accidental — the folder hierarchy *is* the specification. Every level adds context:

```
for_<TypeUnderTest>/
├── given/
│   ├── all_dependencies              ← common DI/mock setup
│   └── a_<descriptive_name>          ← reusable context
├── when_<behavior>/                  ← folder for behaviors with multiple outcomes
│   ├── given/                        ← behavior-specific context (optional)
│   │   └── a_<specific_setup>
│   ├── and_<condition>.cs            ← spec file for one outcome
│   ├── and_<condition>/              ← OR a sub-folder when that condition itself has multiple outcomes
│   │   ├── with_<data_state>.cs
│   │   └── without_<requirement>.cs
│   ├── with_<data_state>.cs
│   └── without_<requirement>.cs
└── when_<simple_behavior>.cs         ← single file for single-outcome behaviors
```

The `and_`, `with_`, `without_`, `having_`, `given_` prepositions work **both** as file names and as folder names. Use a folder when there are multiple outcomes under that condition; use a file when there is only one.

**Naming conventions — read them as English sentences:**
| Element | Pattern | Reads as... |
|---|---|---|
| Unit folder | `for_<ClassName>` | "For the Changeset..." |
| Behavior folder | `when_<action>` | "...when adding changes..." |
| Condition folder or spec file | Descriptive preposition | "...and there are differences" |
| Assertion | `should <expected result>` | "...it should return true" |

**Allowed prepositions for spec file/class names (and sub-folder names):**
- `and_*` — additional conditions or compound scenarios
- `with_*` / `without_*` — specific data or state present/absent
- `having_*` — possession or state-based conditions
- `given_*` — precondition scenarios

**Critical naming rule — never embed `when` in a spec file or folder name:**
`when` belongs **only** in `when_<behavior>` folder names. A spec file, spec class, or non-`when_` folder must **never** contain the word `when` anywhere in it. If the name starts with a preposition (`with_`, `and_`, etc.) but also contains `_when_` somewhere in the middle (e.g. `with_a_registered_migration_when_appending_a_generation_1_event`), you have two "whens" in the sentence — which is always wrong.

The fix is to fold the context into the `when_` folder name itself, then use preposition files/folders for the outcomes:

```
# ❌ Wrong — double when in the sentence path
when_appending_event_with_migrations/
└── with_a_registered_migration_when_appending_a_generation_1_event.cs

# ❌ Still wrong — unnecessary extra level when a single flat file suffices
when_appending_event_with_migrations/
└── and_event_is_generation_1/
    └── with_a_registered_migration.cs

# ✅ Correct — context baked into the when_ folder; outcomes are flat files
when_appending_event_with_registered_migration/
├── and_event_is_generation_1.cs
├── and_event_is_generation_2.cs
└── and_event_has_default_value.cs
```

A sub-folder under `when_` is only needed when that condition has its **own** multiple outcomes that warrant further breakdown. If there is only one outcome per condition, use a flat file. This applies to **all languages** (C#, TypeScript, etc.).

## What to Specify

The goal is to cover *decisions and transformations* — code where bugs hide. Simple plumbing that the compiler already validates is noise.

**Write specs for:**
- Caller-visible outcomes and consequential failures
- Decisions and transformations that enforce business rules
- Observable behavior that depends on wiring or coordination

**Do NOT write specs for:**
- Simple auto-properties (`public string Name { get; set; }`)
- Properties returning constructor parameters (`public Key Key => key;`)
- Simple delegation (`public IEnumerable<Property> Properties => mapper.Properties;`)
- Trivial null checks or basic validation without complex logic
- Getters returning injected dependencies

**Avoid file names starting with:** `when_getting_*`, `when_returning_*` — if a spec name starts with "getting" or "returning", it's probably testing a simple getter, which is not worth specifying.

## Choosing the harness

Call the code. A function whose result depends only on its arguments is specified by calling it with those arguments and asserting the result: no host, container or harness. Use a harness (scenario, fixture, in-memory engine) for behavior that exists only in the framework: discovery, attribute- or convention-driven wiring, authorization, persistence-time rules and declarative mappings. Name each such spec after the wiring it proves, and do not repeat through the harness a decision a plain call already proves.

Substitute collaborators (a service, a clock, a sender) freely in a plain call. Never substitute the event store, a read-model store or the pipeline as proof of persistence, projection or pipeline behavior: either make the code a pure function of its inputs, or keep the harness. Harness coverage is an obligation per behavior the framework owns, not a quota. Fast, parallel-safe harnesses are required by [fast-feedback.md](./fast-feedback.instructions.md).

## Multiple Outcomes

Each distinct outcome deserves its own spec file. This keeps specs small, focused, and independently verifiable. When a spec fails, you immediately know *which* outcome broke — no debugging through a multi-assertion file.

- When a behavior has multiple outcomes, create a `when_<behavior>/` folder with separate files for each outcome.
- For simple behaviors with a single outcome, use a single file: `when_<behavior>`.
- Never write a single file that tests an entire class's unrelated behaviors. **C# declarative read-model mappings are the exception:** use one scenario class per read model by default (another only for a sequence that cannot share it, such as a removal or another key), one shared event sequence with captured intermediate states, and many read-only facts for fields and lifecycle outcomes. See [specs.scenarios.csharp.md](./specs.scenarios.csharp.instructions.md) for scenario selection and cost budgets.

## Reusable Context

Contexts capture the "given" part of a specification — the world as it exists before the action under test. They prevent duplicating setup across specs while keeping each spec readable.

- Place in `given/` folder within the unit folder.
- Name with `a_` or `an_` prefix (e.g. `an_observer`, `a_command_pipeline`). This reads naturally: "given an observer, when handling..."
- More specific contexts can use descriptive names (e.g. `two_queries`, `existing_query`).
- Context properties must be accessible to the specs that use them — see language-specific instructions for the exact access modifiers and naming conventions.
- Use the setup phase for context initialization — **never** put the action under test in a reusable context. The action under test belongs only in the concrete spec.
- Contexts can build on each other in layers: `all_dependencies → a_reactor_handler → when_handling`.
- Consider creating `all_dependencies` as a root context that mocks all common dependencies. This avoids duplicating mock creation across unrelated specs.

## Formatting

- Keep assertions concise — prefer single-line assertions where the logic is readable.
- Don't add blank lines between related assertions for the same behavior.

## Language-specific guides

This file is the shared base. For the concrete patterns:

- [specs.csharp.md](./specs.csharp.instructions.md) — C#: the universal `Cratis.Specifications` base + NSubstitute (both profiles; this is what framework/library specs use).
- [specs.scenarios.csharp.md](./specs.scenarios.csharp.instructions.md) — C# **application** profile: the in-process scenario family (`CommandScenario`, `EventScenario`, `ReadModelScenario`, `ReactorScenario`) + out-of-process Chronicle integration.
- [specs.typescript.md](./specs.typescript.instructions.md) — TypeScript framework-package specs (`given()` helper).
- [specs.elixir.md](./specs.elixir.instructions.md) — Elixir: `.exs` scripts in `for_*`/`when_*` folders with no `_test` suffix (never in a release), `should` assertions, `given/` contexts.
- [frontend-testing.md](./frontend-testing.instructions.md) — application frontend specs (view models, React components).

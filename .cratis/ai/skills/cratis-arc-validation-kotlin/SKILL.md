---
name: cratis-arc-validation-kotlin
description: Use when adding shared fluent rules or server-side rejection checks to Kotlin or Java Arc commands and queries. Not for invariants that must hold at append (use cratis-chronicle-constrain-append).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-arc-validation-kotlin/SKILL.md -->

# Validate an Arc command or query in Kotlin or Java

Start with shared fluent rules for literal member checks. Arc also turns them
into generated TypeScript client checks. Choose [imperative validators](references/server-validators.md)
when a rule needs services, a cross-field decision, or access to a query request.
Choose [model and concept rules](references/model-validation.md) when a rule
belongs wherever a type appears, or when opting out of validation on one edge.
For a genuine feature-wide policy, read [pipeline filters](references/feature-filters.md);
keep single-artifact access checks in authorization.


## Shared fluent rules — server and generated TypeScript

Use `FluentModelValidator<T>` for a literal member rule that must run
identically on the server and in the generated client. It is a public, final,
top-level class over one concrete model, with one public no-argument
constructor and a single `init` block containing only direct `ruleFor(...)`
chains with literal arguments — KSP statically compiles this shape, so no
lambda, computed accessor, or helper method is allowed inside it.

```kotlin
package example.tasks

import io.cratis.arc.validation.FluentModelValidator

class CreateTaskRules : FluentModelValidator<CreateTask>(CreateTask::class.java) {
    init {
        ruleFor("title").notEmpty().maxLength(120)
    }
}
```

```java
package example.tasks;

import io.cratis.arc.validation.FluentModelValidator;

public final class CreateTaskRules extends FluentModelValidator<CreateTask> {
    public CreateTaskRules() {
        super(CreateTask.class);
        ruleFor("title").notEmpty();
    }
}
```

Java uses the ordinary constructor and method calls — no Kotlin lambda or
`Continuation`. Records with default accessors or accessors that simply return the backing value, and
public fields are supported.

### The rule vocabulary

| Rule | Checks |
| --- | --- |
| `notNull()` | value is not `null` |
| `notEmpty()` | non-blank string |
| `minLength(n)` / `maxLength(n)` / `length(min, max)` | string length |
| `emailAddress()` | email shape |
| `phone()` | digits/whitespace/parens/plus/hyphen only |
| `url()` | `http://`/`https://` prefix |
| `matches(regex)` | regex match |
| `greaterThan(n)` / `greaterThanOrEqual(n)` | numeric lower bound |
| `lessThan(n)` / `lessThanOrEqual(n)` | numeric upper bound |
| `withMessage(text)` | overrides the preceding rule's message; replaces only the first `{PropertyName}` token |

There is no shared `creditCard()` fluent rule — use the server-only
`@CreditCard` annotation instead; the generated client has
no matching client-side check for it.

Select **one direct public readable member** per `ruleFor(...)` — not a dotted
path, not an index. Shared rules apply to present nested nodes and collection
siblings automatically: a `null` parent creates no model node, so a child's
`notNull()` does not implicitly require the parent to be present — add a
presence rule on the parent member when the parent itself is required.

### Wire it up

Register nothing by hand. The generated module registers every discovered
`FluentModelValidator` automatically.

The Arc Gradle plugin wires the dependency index automatically. Keep the
default module name and dependency selection unless the build needs an override.
A manual KSP build must provide the extracted index; use the Arc Kotlin build
setup guide for that path.

## Verify

Build to regenerate the proxy. For an empty title, the generated client and
server should both reject with a `title` finding. Exercise execution through
`cratis-arc-testing-kotlin` and verify no handler effect. If the finding is
absent, check whether the generated artifact module includes the rule class and
whether the selected member is public and readable. A missing dependency does
not prove the rule ran.

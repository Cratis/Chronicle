<!-- cratis-ai-managed: skills/cratis-arc-validation-kotlin/references/model-validation.md -->
# Apply validation to a model or concept

## `FundamentalsConceptValidator<TConcept>`

Put a reusable invariant on the shared `io.cratis.fundamentals.concepts.ConceptAs`
type. `FundamentalsConceptValidator` matches the exact runtime concept class;
read its primitive via `value()`. The rule runs wherever present concept values
appear in the model graph, and results attach to the owning member. This example
assumes `TaskTitle` is an application concept over `String`:

```kotlin
import io.cratis.arc.results.ValidationResult
import io.cratis.arc.validation.FundamentalsConceptValidator
import org.springframework.stereotype.Component

@Component
class TaskTitleValidator : FundamentalsConceptValidator<TaskTitle> {
    override val conceptType = TaskTitle::class.java

    override fun validate(concept: TaskTitle): List<ValidationResult> =
        if (concept.value().isBlank()) listOf(ValidationResult.error("A task title is required.")) else emptyList()
}
```

Concept rules run independently of Jakarta `@Valid` and do not require a
Jakarta `Validator` bean. Exclude one direct edge deliberately with
`ConceptValidationExclusion(ownerType, member)` — the owner must match the
**exact runtime class**, and the member must be one direct public property (or
Java record component/field) whose *declared* type implements `ConceptAs`. A
scalar root, a collection element, or a nested path cannot be excluded this
way — register the nested owner type and its direct member instead. Excluding
an edge suppresses concept-rule execution there, including
`FundamentalsConceptValidator`; owner rules, exact `ModelValidator` rules,
Jakarta constraints, and root typed validators still run.

## `ModelValidator<T>`

A server-only rule reused by command roots, nested models, and supplied query
arguments, matched by **exact runtime class** (not subclasses or interfaces).
Nodes run parent-before-child, model rules before concept rules; records use
declaration order, Kotlin public properties use alphabetical order. Java
implementations use `BlockingModelValidator`/`AsyncModelValidator` with the
matching adapter, published as a `ModelValidator` bean.

## Jakarta constraints

When Spring has a Jakarta `Validator` bean (add `spring-boot-starter-validation`
for one), the starter installs a command/query filter automatically. It
validates `@Valid`-marked nested objects, arrays, iterables, and maps; maps a
path like `items[0].name` into Arc member paths; and terminates safely on
cyclic graphs. `@Phone`, `@Url`, `@CreditCard` are Jakarta constraints that
work from both Kotlin and Java; `@Phone`/`@Url` also emit matching generated
TypeScript rules, while `@CreditCard` stays server-only because the
client runtime has no compatible check. `null` is always valid for these three
— pair with `@NotNull` when absence itself is invalid.

## Opt a member out

```kotlin
import io.cratis.arc.validation.IgnoreValidation

data class CreateTask(
    @IgnoreValidation val internalNote: String?,
    val title: String
)
```

`@IgnoreValidation` cuts one logical validation edge while keeping
serialization and binding intact — it is not `@JsonIgnore`. Kotlin accepts it
on the property, `@field:`, or `@get:` placement; Java accepts it on a field,
bean getter, or record component. Nonignored siblings and independently
validated child roots still run.

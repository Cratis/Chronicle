<!-- cratis-ai-managed: skills/cratis-arc-validate-command/references/kotlin.md -->
# Kotlin: reject invalid input before the write

For a literal field check, add a top-level rule class beside the existing
command. The Arc compiler discovers it through the generated module:

```kotlin
import io.cratis.arc.validation.FluentModelValidator

class CreateTaskRules : FluentModelValidator<CreateTask>(CreateTask::class.java) {
    init {
        ruleFor("title").notEmpty()
    }
}
```

Choose a Spring `CommandValidator<CreateTask>` bean for a server-only rule that
needs services or an imperative decision. Read `cratis-arc-validation-kotlin`
for its suspending signature and result factories.

Run the command pipeline with a blank title. Verify the `title` finding and no
handler effect; then run a valid title and check the expected effect. If the
field rule is missing, verify that the generated module registers the class and
that the selected member is public and readable.

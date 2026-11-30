<!-- cratis-ai-managed: skills/cratis-arc-validate-command/references/java.md -->
# Java: reject invalid input before the write

For a literal field check, add a top-level class beside the existing command.
The Arc compiler discovers it through the generated module:

```java
import io.cratis.arc.validation.FluentModelValidator;

public final class CreateTaskRules extends FluentModelValidator<CreateTask> {
    public CreateTaskRules() {
        super(CreateTask.class);
        ruleFor("title").notEmpty();
    }
}
```

Choose `BlockingCommandValidator<CreateTask>` for a synchronous server-only
rule. Implement `getCommandType()` and `validate(CreateTask, CommandContext)`;
return a `List<ValidationResult>` with a member path on refusal. Spring collects
`CommandValidator<?>`, so expose it with `new BlockingCommandValidatorAdapter<>(validator)`
from an `@Bean`. Import the blocking interface and adapter from
`io.cratis.arc.java`, the command SPI from `io.cratis.arc.commands`, and
`ValidationResult` from `io.cratis.arc.results`.

Run the pipeline with a blank title. Expect a `title` finding and no handler
effect. If absent, check the generated module for a fluent rule or the adapter
bean for an imperative rule. A valid title should reach the handler once.

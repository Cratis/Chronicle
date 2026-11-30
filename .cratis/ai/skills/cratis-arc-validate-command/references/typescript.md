<!-- cratis-ai-managed: skills/cratis-arc-validate-command/references/typescript.md -->
# TypeScript: reject invalid input before the write

Put an exported validator beside the existing `RegisterTask`:

```typescript
import { CommandValidator, validator } from '@cratis/arc.core';

@validator(RegisterTask)
export class RegisterTaskValidator extends CommandValidator<RegisterTask> {
    constructor() {
        super();
        this.ruleFor(command => command.title).notEmpty();
    }
}
```

Use the slice’s artifact discovery, or register the command and validator with
`builder.add(RegisterTask, RegisterTaskValidator)` when registering explicitly.
Execute an empty title through Arc and assert a finding with member `title`,
reason `rule`, and no handler effect. If absent, check the validator is
registered for the exact model class. Execute a valid title and verify the
expected effect. See `cratis-arc-validation-typescript` when a rule needs
services, stored state, or query arguments.

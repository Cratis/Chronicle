<!-- cratis-ai-managed: skills/cratis-arc-validate-command/references/go.md -->
# Go: reject invalid input before the write

Start with a top-level required tag on the existing field:

```go
Name string `json:"name" validate:"required"`
```

For strings this rejects empty and whitespace-only input. A supplied `0` or
`false` is not empty. Use a command’s `Validate(context.Context)
([]validation.Result, error)` method for rules that need more than a tag. The
registered type must have that method in its method set; a value registration
will not pick up a pointer receiver. Use `commands.WithValidator` when a rule
belongs to the registration rather than the model.

Execute a blank name through the pipeline. Assert a finding for wire member
`name` and no write, not just a nil Go error: ordinary validation can refuse
without a Go error. If there is no finding, check the registered method set and
whether the command opted out of model validation. Execute a valid name and
verify one write.

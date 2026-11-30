<!-- cratis-ai-managed: skills/cratis-arc-validate-command/references/elixir.md -->
# Elixir: reject invalid input before the write

Add the literal constraint inside the existing command schema:

```elixir
field :name, :string, required: true
```

Choose `validate/2` when the rule needs more than a field declaration. Return
`:ok` or `{:error, Cratis.Arc.Validation.error(message, [:name])}`; the callback
runs after declarative checks. Unlike command severity, query admission and
authorization are not controlled by `X-Allowed-Severity`.

Execute an empty name through Arc. Expect 400 with `isValid: false`, a finding
for `name`, and no append. If the finding is missing, check the rule is on the
command’s schema and the request reached validation rather than failing binding
or authorization. A valid name should reach the handler. Use an append
constraint for a unique name and handle `constraintViolation` on conflict.

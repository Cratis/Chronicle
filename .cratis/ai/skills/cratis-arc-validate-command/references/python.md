<!-- cratis-ai-managed: skills/cratis-arc-validate-command/references/python.md -->
# Python: validate a command

Arc returns blocking input findings and business refusals as `ValidationResult` entries in the command result (`400`). Bind and validate inputs before making the authoritative decision in `provide` or `handle`.

- **Field rules** are Pydantic constraints evaluated when the body binds (`Field(min_length=2, max_length=50)`, `gt`/`ge`/`lt`/`le`, `pattern`) and generated into the TypeScript proxy validator, so the browser rejects first. Constrain a query argument with `Annotated[str, Field(min_length=2)]`.
- **Input checks** that need code go in a `validate` method (which may be `async` or take services) or a registered `@validator(Command)` function. These also run during preflight. Put the authoritative lookup and business refusal in `provide` or `handle`:

```python
from cratis_arc import ValidationResult, command, validator

@command
class PlaceOrder(BaseModel):
    sku: str
    quantity: int

    def provide(self, catalog: Catalog) -> ValidationResult | None:
        if catalog.price_of(self.sku) is None:
            return ValidationResult.error("No such product", ["sku"])
        return None

@validator(PlaceOrder)
def not_thirteen(command: PlaceOrder) -> ValidationResult | None:
    return ValidationResult.warning("Thirteen is unlucky", ["quantity"]) if command.quantity == 13 else None
```

- `validate` returns `None`, `True` or an empty list (valid), a `ValidationResult` or list, a string (one error) or `False`. A `validate` that raises fails with reason `validatorFailed` without exposing the exception.
- `ValidationResult.error`, `.warning` and `.information` have severity 3, 2 and 1; `members` take the Python or wire name and the result carries the wire name. By default every result blocks; a client's `X-Allowed-Severity` lets lower severities pass, never errors, and `treat_warnings_as_errors=True` keeps warnings blocking.
- A `ValidationResult` or `Result.failure(...)` returned by `provide` or `handle` refuses execution without applying the input warning allowance.
- Binding type or parse failures have reason `malformedRequest`; violated field constraints have reason `rule`. Other reasons include `validatorFailed`, `dependencyUnavailable`, `frameworkFailure`, `constraintViolation`, `concurrencyViolation`. Match on `reason`, never message text.
- `POST <command route>/validate` and `Scenario.validate(command)` run authorization and validation without `provide` or `handle`. Build an invalid command for a test with `model_construct`, since the constructor refuses it.
- Done when an invalid body answers `400` with the expected `members` and `reason`, and a valid one reaches `handle`.

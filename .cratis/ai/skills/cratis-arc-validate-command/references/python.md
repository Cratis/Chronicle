<!-- cratis-ai-managed: skills/cratis-arc-validate-command/references/python.md -->
# Python: validate a command

Validation has two layers, both producing a `ValidationResult` in the command result (`400`); nothing after validation runs.

- **Field rules** are Pydantic constraints evaluated when the body binds (`Field(min_length=2, max_length=50)`, `gt`/`ge`/`lt`/`le`, `pattern`) and generated into the TypeScript proxy validator, so the browser rejects first. Constrain a query argument with `Annotated[str, Field(min_length=2)]`.
- **State-dependent rules** go in a `validate` method (may be `async`, may ask for services) or a registered `@validator(Command)` function:

```python
from cratis_arc import ValidationResult, command, validator

@command
class PlaceOrder(BaseModel):
    sku: str
    quantity: int

    def validate(self, catalog: Catalog) -> ValidationResult | None:
        if catalog.price_of(self.sku) is None:
            return ValidationResult.error("No such product", ["sku"])
        return None

@validator(PlaceOrder)
def not_thirteen(command: PlaceOrder) -> ValidationResult | None:
    return ValidationResult.warning("Thirteen is unlucky", ["quantity"]) if command.quantity == 13 else None
```

- `validate` returns `None`, `True` or an empty list (valid), a `ValidationResult` or list, a string (one error) or `False`. A `validate` that raises fails with reason `validatorFailed` without exposing the exception.
- `ValidationResult.error`, `.warning` and `.information` have severity 3, 2 and 1; `members` take the Python or wire name and the result carries the wire name. By default every result blocks; a client's `X-Allowed-Severity` lets lower severities pass, never errors, and `treat_warnings_as_errors=True` keeps warnings blocking.
- Reasons: `rule`, `malformedRequest`, `validatorFailed`, `dependencyUnavailable`, `frameworkFailure`, `constraintViolation`, `concurrencyViolation`. Match on `reason`, never message text.
- `POST <command route>/validate` and `Scenario.validate(command)` run authorization and validation without `provide` or `handle`. Build an invalid command for a test with `model_construct`, since the constructor refuses it.
- Done when an invalid body answers `400` with the expected `members` and `reason`, and a valid one reaches `handle`.

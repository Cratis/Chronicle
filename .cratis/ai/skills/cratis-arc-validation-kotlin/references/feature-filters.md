<!-- cratis-ai-managed: skills/cratis-arc-validation-kotlin/references/feature-filters.md -->
# Enforce a feature-wide pipeline policy

## Reject at feature scope with a pipeline filter

`CommandValidator`, `FundamentalsConceptValidator`, and `ModelValidator` attach rules to a
specific artifact or type. When a rule instead belongs to a whole *feature* —
"everything under the billing package needs the billing role" — writing it on
every command in turn means the next command somebody adds is the one that
forgets it. An `AuthorizationCommandFilter`/`AuthorizationQueryFilter` enforces that
role check once. This example assumes `BILLING_PACKAGE` and `BILLING_ROLE`
name the application’s package and role:

```kotlin
import io.cratis.arc.commands.AuthorizationCommandFilter
import io.cratis.arc.commands.CommandContext
import io.cratis.arc.commands.CommandFilter
import io.cratis.arc.results.CommandResult
import org.springframework.context.annotation.Bean

class BillingCommandFilter : AuthorizationCommandFilter {
    override suspend fun execute(context: CommandContext): CommandResult<*> {
        if (!context.commandType.name.startsWith("$BILLING_PACKAGE.")) {
            return CommandResult.success(context.correlationId)
        }
        return if (context.principal.isInRole(BILLING_ROLE)) {
            CommandResult.success(context.correlationId)
        } else {
            CommandResult.unauthorized(context.correlationId, "Role '$BILLING_ROLE' is required.")
        }
    }
}

@Bean
fun billingCommandFilter(): CommandFilter = BillingCommandFilter()
```

- An `AuthorizationQueryFilter` takes the same shape against `QueryContext`, matched on the
  query's fully qualified name; it runs for an observable query too, at
  subscription time, so one rule covers both the one-shot `GET` and the live
  subscription.
- A filter that does not apply to the artifact in front of it must return
  success and get out of the way — that first check is what keeps a feature's
  rule scoped to the feature instead of becoming a global one by accident.
- Java implements `BlockingCommandFilter`/`BlockingQueryFilter` (synchronous)
  or `AsyncCommandFilter`/`AsyncQueryFilter` (`CompletionStage`), registered
  through the matching `*FilterAdapter`.
- Filters run in Spring `@Order` sequence — that order is the complete rule,
  with one exception: a filter implementing `AuthorizationCommandFilter` /
  `AuthorizationQueryFilter` always runs before the rest, regardless of its
  own `@Order`, so a denial is never reached after a filter that already
  caused an effect.
- Reach for a filter only when the rule genuinely spans artifacts. A rule
  about one command or query reads closer to the code it governs, and stays
  visible in the generated client and OpenAPI document, as `@Authorize`/
  `@Roles` or one of the validators above — prefer those first.

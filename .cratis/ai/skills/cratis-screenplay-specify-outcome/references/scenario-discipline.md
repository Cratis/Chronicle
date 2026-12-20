<!-- cratis-ai-managed: skills/cratis-screenplay-specify-outcome/references/scenario-discipline.md -->
# Scenario discipline

## Contents

- The rule lives in the steps
- Show only the deciding values
- Business rules, not technical guarantees
- Refusal messages in domain language
- Example values
- Check before reporting

Apply this to every specification you write or review. Names are illustrative: a studio schedules workshops and guests book seats. The command `BookSeat` reads the view `SeatsLeft` under `command reads protected` and refuses with "The workshop is full".

## The rule lives in the steps

`description` is report-only: the runner never reads it. A rule stated only there is not checked, so put it in `given`, `when` and `then`.

This specification passes and proves nothing about seats:

```play excerpt
specification RefusingAFullWorkshop
  description "Robin cannot book Pottery basics because Sam took the only seat"
  given caller as Attendee
  when RobinBooks
  then error
```

No workshop exists in its history, so the command is refused because the view is missing, and a bare `then error` accepts any refusal other than an authorization denial. Move every fact of the description into a step:

```play excerpt
example PotteryScheduled : WorkshopScheduled
  for "11111111-1111-4111-8111-111111111111"
  title = "Pottery basics"
  seats = 12

specification RefusingAFullWorkshop
  description "A workshop with no seats left takes no more bookings"
  given PotteryScheduled seats = 1
  given SeatBooked
    for "11111111-1111-4111-8111-111111111111"
    attendee = "Sam"
  given caller as Attendee
  when RobinBooks
  then error "The workshop is full"
```

- **State the rule reads** goes in a `given`: the facts that established it, or a seeded read model as the skill's "The decision reads state" entry describes. Leave the givens empty only for a first-ever action or an input refused whatever the history.
- **The values the rule decides on** go on the `when` step.
- **The outcome** goes in `then`: the expected fact or state with its values, or `then error "<message>"`. A refusal that witnesses a rule always names the message, because a bare `then error` cannot tell one refusal from another.
- **`description`** keeps only the rule as a general statement, which the values cannot show. Do not repeat values there.

Done when someone who reads only the steps, never the description, can say why the outcome follows.

## Show only the deciding values

A value is deciding when changing it changes the outcome or breaks the link between the steps:

- the values the rule decides on (the one seat, the date on the wrong side of a deadline);
- the identifier that links the steps, written as the same literal in the givens, the action and the outcome;
- the asserted outcome.

Every other value hides the rule. Screenplay still requires some of them, so keep them out of sight instead of leaving them out:

| Step | What the language requires | How to show only the deciding values |
| --- | --- | --- |
| `given <Event>`, `when <Command>`, `when append <Event>`, `then <Event>` | Every required property, or the model does not bind (`PLAY0524`) | Carry the other values in a typed `example` and override the deciding value on the step: `given PotteryScheduled seats = 1` |
| `then readmodel`, `then query` `result` | Only the properties you state are compared | State the key and the properties the rule changes. Add `exactly` only when the absence of other properties is the promise |
| A record under `then returns` | Only the fields you state are compared, and at least one must be stated. There is no `exactly` form | State the fields the rule decides |
| `then invokes` | Only the values you state are compared | State the values the hand-over depends on |

Keep a deciding value on the step even when an example already holds the same value. In the specification above, `seats = 1` is the rule, so it is written on the `given` line.

## Business rules, not technical guarantees

A case earns a specification when the owner of the behavior would recognize the rule and could argue about it. Each of these is a case:

- every rule the model declares with a message (`validate`, `require`, a constraint): one accepted and one refused example;
- a state that makes the action invalid: booking a seat in a cancelled workshop;
- a repeated business action: cancelling a workshop that is already cancelled, booking a guest who already has a seat;
- an authorization denial the model declares;
- a different valid outcome on either side of a limit;
- an answer or failure of another system that the model records as a fact;
- a reversal and what it releases.

Do not write a specification for a technical guarantee. It says nothing about the domain, and most of these cannot be proven here:

| Not a case | Why |
| --- | --- |
| A missing required value, or a value of the wrong type | Values are typed and a step without a required property does not bind. No rule decides anything |
| Two generated identifiers that collide | The scenario pins every generated value, so a collision is something you would construct, not a rule |
| The same request delivered twice, or retried after a timeout | A specification performs one action. Prove once-only handling with `cratis-specifications-exercise-backend` (profile `cratis/application`) when the owner needs that promise |
| Two callers racing | The same: one action, in memory |
| A store, network or process failure | The reference runner starts none of them |

The test for a repeat: if the person did the business action again (pressed Cancel on a cancelled workshop), it is a case. If the transport delivered one action twice, it is not.

If a rule the owner states has no declaration in the model, do not write a specification that cannot fail. Record it as an open domain question in the [coverage worksheet](coverage-worksheet.md) and return to the model.

## Refusal messages in domain language

`then error "<message>"` must equal the message the rule declares, so the wording is decided on the rule, not in the specification.

- The message is the reason as the person who is refused would read it: "The workshop is full".
- It names no identifier, type or internal name, and repeats no value from one example, because the same rule refuses every other input too.
- A rule with no message gets a default one. Add a `message` to the rule (`cratis-screenplay-declare-slice`) before you specify its refusal.
- A refusal the platform words itself, such as a protected read that finds no instance, is asserted with that wording as it stands.

## Example values

1. **Read first.** Before choosing a value, read the `example` declarations and specifications the slice already has, and those of the slice that owns each event you replay. In a model workspace, the `screenplay` server's `find-fixtures` tool lists the values in effect and where each comes from.
2. **Reuse.** Use the same value for the same thing in every step and every neighboring slice: one workshop identifier, one attendee name. The scenarios then read as one story.
3. **Never change an existing example to fit a new scenario.** Every specification that uses it inherits the change and may pass or fail for a new reason. Override the value on the step, or declare another example.
4. **Keep values short and from the domain:** "Pottery basics", 12 seats, "Robin". No placeholders such as "test" or "foo". One value per property.
5. **Take the type from the declaration,** never from the property's name. A `Uuid` value is a complete UUID literal.
6. **Name an example for what it is** in the domain (`PotteryScheduled`, `RobinBooks`), never by number.

When you hand off, list the examples you added, the ones you reused and any existing value that contradicts another.

## Check before reporting

- No specification has a rule that appears only in its `description`.
- No rule that depends on earlier facts has empty givens.
- Every refusal that witnesses a rule names its message.
- The deciding values are visible on the steps; the rest sit in examples.
- No specification covers a technical guarantee from the table above.
- No existing example was changed.

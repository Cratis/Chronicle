<!-- cratis-ai-managed: skills/cratis-screenplay-model-automation/references/reaction-example.md -->
# Delegate a follow-up to a command

This model separates the fact, the command's decision and the handoff. The constraint is per event source: the same welcome on a different source cannot make the command refuse.

```play
reaction batches atomic

concept MemberId : Uuid

policy Onboarding
  require role "Onboarding"

module Induction
  feature Members
    slice StateChange RegisterMember
      command RegisterMember
        memberId MemberId identifier
        name     String
        produces MemberRegistered
          for memberId
          name = name

      event MemberRegistered
        name String

      screen Registration
        action RegisterMember for screen

    slice StateChange RequestWelcome
      event WelcomeRequested
        name String

      constraint OneWelcomePerMember
        unique event WelcomeRequested

      command RequestWelcome
        memberId MemberId identifier
        name     String
        authorize Onboarding
        produces WelcomeRequested
          for memberId
          name = name

      specification RefusingASecondWelcome
        given caller
          authenticated
          role "Onboarding"
        given WelcomeRequested
          for "11111111-1111-4111-8111-111111111111"
          name = "Robin"
        when RequestWelcome
          memberId = "11111111-1111-4111-8111-111111111111"
          name     = "Robin"
        then error "Constraint 'OneWelcomePerMember' is violated: the event source already has the constrained event."

    slice Automation WelcomeNewMember
      reaction WelcomeOnRegistration
        runs as system role "Onboarding"
        when MemberRegistered
          name
          invokes RequestWelcome
            memberId = $eventSourceId
            name     = name
            on refused by constraint OneWelcomePerMember
              acknowledge

      specification RegisteringAMemberRequestsAWelcome
        when append MemberRegistered
          for "11111111-1111-4111-8111-111111111111"
          name = "Robin"
        then invokes RequestWelcome
          memberId = "11111111-1111-4111-8111-111111111111"
          name     = "Robin"

```

## Prove acknowledgement separately

The Automation specification above checks only the handoff. A cross-slice `then invokes` matches either acceptance or refusal, and `then no events` cannot distinguish them: the reference runner discards a foreign command's facts.

To check the branch in memory, use a same-slice fixture containing the reaction, invoked command, its output event and its constraint (keep the triggering event). Add a successful first delivery that asserts `WelcomeRequested` for the addressed member; this establishes that the local command's fact is observable. Then add this recovery scenario in that same Automation slice:

```play excerpt
specification AcknowledgingAnAlreadyRequestedWelcome
  given MemberRegistered
    for "11111111-1111-4111-8111-111111111111"
    name = "Robin"
  given WelcomeRequested
    for "11111111-1111-4111-8111-111111111111"
    name = "Robin"
  when redelivered MemberRegistered to WelcomeOnRegistration
  then no events
  then invokes RequestWelcome
    memberId = "11111111-1111-4111-8111-111111111111"
    name = "Robin"
```

An unhandled refusal fails this success expectation; acceptance would append an unexpected local fact. To verify the actual cross-slice deployment instead, seed the constrained fact in the real namespace on the mapped source, redeliver the original occurrence, and assert both the command's typed constraint refusal and successful handling without a second append. Do not infer either result from an invocation trace alone.

<!-- cratis-ai-managed: skills/cratis-screenplay-streams-and-consistency/references/evolution-example.md -->
# Example: evolving persisted events

A complete design-mode model showing the three evolution routes from `evolution.md`: a new
generation (compatible change), an identity-aware rename that keeps the authored stored-name
intent as an `id` pin, and a changed meaning that becomes a new event.
Binding `storedName` does not prove rendered stored-history compatibility; verify that the chosen renderer preserves it.
See [event evolution](evolution.md) for the deployment boundary. A reader must explicitly admit generations, differing stored names and enum pins, or refuse the model.

```screenplay
// cratis-screenplay-streams-and-consistency: event evolution, complete model example.
// - MembershipRenewed: a compatible change (new property with a defined default for old facts),
//   declared as generation 2 in full beside generation 1, in the same slice.
// - MembershipPaused: the persisted event formerly stored as "MembershipSuspended"; renamed
//   through the identity-aware path, which carries the old storedName.
// - MembershipEnded vs MembershipTerminatedForBreach: a change of meaning is a NEW event, not
//   a generation.
// Screenplay does not express migrations/upcasters; the
// target must convert generation 1 facts and preserve the stored name.

concept MembershipId : Uuid

module Membership
  feature Renewals
    slice StateChange RenewMembership
      description "Renewal records the period length; generation 1 facts were always 12 months"
      command RenewMembership
        membershipId MembershipId identifier
        months       Int
        validate
          months > 0 message "A renewal covers at least one month"
        produces MembershipRenewed
          for membershipId
          months = months
      event MembershipRenewed generation 1
      event MembershipRenewed generation 2
        months Int
      screen RenewMembership
        action RenewMembership for screen
      specification RenewingForSixMonths
        when RenewMembership
          membershipId = "5b0f4c3e-2d1a-4e6b-8f7c-9a1b2c3d4e05"
          months       = 6
        then MembershipRenewed
          for "5b0f4c3e-2d1a-4e6b-8f7c-9a1b2c3d4e05"
          months = 6

    slice StateChange PauseMembership
      command PauseMembership
        membershipId MembershipId identifier
        produces MembershipPaused
          for membershipId
      event MembershipPaused
        id "MembershipSuspended"
      screen PauseMembership
        action PauseMembership for screen

    slice StateChange EndMembership
      description "Ending by the member and termination for breach are different facts"
      command EndMembership
        membershipId MembershipId identifier
        forBreach    Bool
        produces when forBreach == false
          MembershipEnded
            for membershipId
        produces when forBreach == true
          MembershipTerminatedForBreach
            for membershipId
      event MembershipEnded
      event MembershipTerminatedForBreach
      screen EndMembership
        action EndMembership for screen
      specification EndingByChoice
        when EndMembership
          membershipId = "5b0f4c3e-2d1a-4e6b-8f7c-9a1b2c3d4e05"
          forBreach    = false
        then MembershipEnded
          for "5b0f4c3e-2d1a-4e6b-8f7c-9a1b2c3d4e05"
```

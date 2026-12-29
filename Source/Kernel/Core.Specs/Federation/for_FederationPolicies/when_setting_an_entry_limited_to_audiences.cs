// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPolicies;

public class when_setting_an_entry_limited_to_audiences : given.a_peer_admission
{
    FederationPolicyEntry _entry;
    Exception? _invalid;

    async Task Because()
    {
        await _policies.Set("acme", FederationDirection.AcceptorOutbound, "store", "ns", false, ["invited", "mail-requested"], "alice", ["lobby-b", "lobby-a", "lobby-a"], ["invited"]);
        _entry = (await _registry.FindPolicy("acme")).EntryFor(FederationDirection.AcceptorOutbound)!;
        _invalid = await Catch.Exception(() => _policies.Set("acme", FederationDirection.AcceptorInbound, "store", "ns", false, ["invited"], "alice", null, ["other"]));
    }

    [Fact] void should_keep_the_audiences_once_and_in_order() => string.Join(',', _entry.Audiences!).ShouldEqual("lobby-a,lobby-b");
    [Fact] void should_keep_the_event_types_that_may_carry_protected_values() => string.Join(',', _entry.ProtectedEventTypes!).ShouldEqual("invited");
    [Fact] void should_refuse_a_protected_event_type_that_is_not_allowed() => _invalid.ShouldBeOfExactType<InvalidFederationPolicy>();
}

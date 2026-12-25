// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_setting_a_grant_limited_to_audiences : given.a_federation_registry
{
    IReadOnlyList<FederationGrantState> _grants;
    FederationGrantSet _event;
    Exception? _invalid;

    async Task Because()
    {
        await _registry.SetGrant(Grant(allPublic: false, eventTypes: ["invited", "mail-requested"]) with
        {
            Audiences = ["b", "a", "a", " "],
            ProtectedEventTypes = ["invited"]
        });
        _event = (FederationGrantSet)_appended[0].Content;
        _grants = await _registry.GetGrants();
        _invalid = await Catch.Exception(() => _registry.SetGrant(Grant(allPublic: false, eventTypes: ["invited"]) with { ProtectedEventTypes = ["something-else"] }));
    }

    [Fact] void should_record_the_audiences_once_and_in_order() => string.Join(',', _event.Audiences!).ShouldEqual("a,b");
    [Fact] void should_record_the_event_types_that_may_carry_protected_values() => string.Join(',', _event.ProtectedEventTypes!).ShouldEqual("invited");
    [Fact] void should_expose_the_audiences_on_the_grant() => string.Join(',', _grants.Single().Audiences!).ShouldEqual("a,b");
    [Fact] void should_refuse_a_protected_event_type_that_is_not_granted() => _invalid.ShouldBeOfExactType<InvalidFederationGrant>();
}

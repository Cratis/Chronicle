// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Federation;

namespace Cratis.Chronicle.Federation.for_FederationPolicies;

public class when_setting_a_policy_limited_to_audiences : given.policies_on_a_substitute_kernel
{
    SetFederationPolicyRequest _request;

    void Establish() =>
        _wire.SetFederationPolicy(Arg.Any<SetFederationPolicyRequest>(), Arg.Any<ProtoBuf.Grpc.CallContext>())
            .Returns(call =>
            {
                _request = call.Arg<SetFederationPolicyRequest>();
                return new CommandResult();
            });

    Task Because() => _policies.Set(
        "acme",
        new(FederationDirection.AcceptorOutbound, "customer-store", "acme", false, ["Invited"], ["lobby-a"], ["Invited"]));

    [Fact] void should_send_the_audiences() => string.Join(',', _request.Audiences!).ShouldEqual("lobby-a");
    [Fact] void should_send_the_event_types_that_may_carry_protected_values() => string.Join(',', _request.ProtectedEventTypes!).ShouldEqual("Invited");
}

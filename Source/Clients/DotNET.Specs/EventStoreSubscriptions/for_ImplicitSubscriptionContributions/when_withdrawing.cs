// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Core;

namespace Cratis.Chronicle.EventStoreSubscriptions.for_ImplicitSubscriptionContributions;

[PerFactSpecificationLifecycle]
public class when_withdrawing : given.contributions_over_a_gateway
{
    [Fact]
    async Task should_withdraw_the_owners_contribution()
    {
        await Create().Withdraw("app/projection/inventory", "other");

        await _gateway.Received(1).Withdraw("other", "app/projection/inventory");
    }

    [Fact]
    async Task should_not_fail_when_the_kernel_does_not_know_the_operation()
    {
        _gateway.Withdraw(Arg.Any<string>(), Arg.Any<string>()).Returns<Task>(_ => throw new RpcException(new Status(StatusCode.Unimplemented, "no")));

        await Create().Withdraw("app", "other");
    }

    [Fact]
    async Task should_not_call_the_kernel_when_unsupported()
    {
        _supported = false;

        await Create().Withdraw("app", "other");

        await _gateway.DidNotReceiveWithAnyArgs().Withdraw(default!, default!);
    }
}

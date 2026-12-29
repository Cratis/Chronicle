// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Federation;

namespace Cratis.Chronicle.Server.for_FederationEnrollmentWorker;

public class when_the_installed_identity_cannot_be_unwrapped : given.a_worker_with_a_configured_code
{
    readonly TaskCompletionSource _renewing = new(TaskCreationOptions.RunContinuationsAsynchronously);

    void Establish()
    {
        _identities.Get().Returns(Task.FromException<FederationEnrolledIdentity?>(new FederationIdentityUnreadable("serial", "another-enrollment")));
        _enrollment.RenewIfDue(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _renewing.TrySetResult();
            return false;
        });
    }

    Task Because() => RunUntil(_renewing.Task);

    [Fact] void should_redeem_the_configured_code() => _enrollment.Received(1).Redeem(Code, Arg.Any<CancellationToken>());
    [Fact] void should_remove_the_redeemed_code() => File.Exists(_codePath).ShouldBeFalse();
}

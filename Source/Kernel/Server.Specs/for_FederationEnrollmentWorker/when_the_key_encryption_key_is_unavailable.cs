// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Federation;

namespace Cratis.Chronicle.Server.for_FederationEnrollmentWorker;

public class when_the_key_encryption_key_is_unavailable : given.a_worker_with_a_configured_code
{
    readonly TaskCompletionSource _asked = new(TaskCreationOptions.RunContinuationsAsynchronously);

    void Establish() => _identities.Get().Returns(_ =>
    {
        _asked.TrySetResult();
        return Task.FromException<FederationEnrolledIdentity?>(new FederationKeyEncryptionKeyUnavailable("the file is not mounted yet"));
    });

    Task Because() => RunUntil(_asked.Task);

    [Fact] void should_not_redeem_the_configured_code() => _enrollment.DidNotReceive().Redeem(Arg.Any<string>(), Arg.Any<CancellationToken>());
    [Fact] void should_keep_the_configured_code() => File.Exists(_codePath).ShouldBeTrue();
}

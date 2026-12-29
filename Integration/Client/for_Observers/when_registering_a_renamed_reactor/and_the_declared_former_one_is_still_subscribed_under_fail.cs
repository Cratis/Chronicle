// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Discovery;

namespace Cratis.Chronicle.Integration.for_Observers.when_registering_a_renamed_reactor;

[Collection(ChronicleCollection.Name)]
public class and_the_declared_former_one_is_still_subscribed_under_fail(ChronicleFixture fixture) : given.a_renamed_client(fixture)
{
    async Task Because() => await RegisterRenamed(false, ArtifactIdentityDriftPolicy.Fail, typeof(Declared.SendWelcomeNotification));

    [Fact] void should_refuse_registration() => _failure.ShouldBeOfExactType<ArtifactIdentityDriftDetected>();
    [Fact] void should_publish_the_registration_failure() => _renamedStore.Registration.Failure.ShouldEqual(_failure);
    [Fact] void should_retain_the_subscribed_rename() => _renamedStore.Registration.IdentityDrift.Single().DeclaredRename!.Subscription.ShouldEqual(FormerObserverSubscription.Subscribed);
}

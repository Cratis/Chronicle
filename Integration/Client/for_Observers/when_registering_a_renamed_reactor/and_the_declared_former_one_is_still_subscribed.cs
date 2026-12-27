// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Discovery;

namespace Cratis.Chronicle.Integration.for_Observers.when_registering_a_renamed_reactor;

[Collection(ChronicleCollection.Name)]
public class and_the_declared_former_one_is_still_subscribed(ChronicleFixture fixture) : given.a_renamed_client(fixture)
{
    async Task Because() => await RegisterRenamed(false, reactorType: typeof(Declared.SendWelcomeNotification));

    [Fact] void should_register_successfully() => _failure.ShouldBeNull();

    [Fact]
    void should_report_the_declared_rename_even_with_the_original_still_subscribed()
    {
        var finding = _renamedStore.Registration.IdentityDrift.Single();
        finding.Kind.ShouldEqual(ArtifactKind.Reactor);
        finding.PreviousId.ShouldEqual(typeof(Original.SendWelcomeEmail).FullName);
        finding.CurrentId.ShouldEqual(typeof(Declared.SendWelcomeNotification).FullName);
        finding.DeclaredRename!.Subscription.ShouldEqual(FormerObserverSubscription.Subscribed);
        finding.DeclaredRename.StartPolicy.ShouldEqual(ObserverStartPolicy.FromSequenceStart);
    }
}

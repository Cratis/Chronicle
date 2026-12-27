// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Contracts.Observation;
using FormerlyKnownAs = Cratis.Chronicle.Observation.FormerlyKnownAsAttribute;

namespace Cratis.Chronicle.Discovery.for_ObserverIdentityDrift.when_finding;

public class and_former_ids_are_declared
{
    const string FormerId = "Original.SendEmail";
    const string CurrentId = "New.SendNotification";

    [Theory]
    [InlineData(ArtifactKind.Reactor, ObserverType.Reactor)]
    [InlineData(ArtifactKind.Reducer, ObserverType.Reducer)]
    public void should_pair_exact_ids_even_when_the_names_differ(ArtifactKind kind, ObserverType type)
    {
        var findings = ObserverIdentityDrift.Find([Stored(FormerId, type)], Current(new DiscoveredArtifact(kind, CurrentId, typeof(SendNotification)))).ToArray();

        findings.Select(_ => (_.Kind, _.PreviousId, _.CurrentId)).ShouldContainOnly((kind, FormerId, CurrentId));
    }

    [Fact]
    public void should_deduplicate_a_repeated_id_but_keep_each_stored_former_id()
    {
        var findings = ObserverIdentityDrift.Find([Stored(FormerId), Stored("Original.SendLetter")], Report(CurrentId)).ToArray();

        findings.Select(_ => _.PreviousId).ShouldContainOnly(FormerId, "Original.SendLetter");
    }

    [Fact]
    public void should_pair_a_former_id_with_each_current_id_that_declares_it()
    {
        var findings = ObserverIdentityDrift.Find([Stored(FormerId)], Current(
            new(ArtifactKind.Reactor, CurrentId, typeof(SendNotification)),
            new(ArtifactKind.Reactor, "New.SendAlert", typeof(SendAlert)))).ToArray();

        findings.Select(_ => _.CurrentId).ShouldContainOnly(CurrentId, "New.SendAlert");
    }

    [Fact]
    public void should_pair_a_former_id_even_when_it_is_still_declared_as_a_current_id()
    {
        var findings = ObserverIdentityDrift.Find([Stored(FormerId)], Current(
            new(ArtifactKind.Reactor, CurrentId, typeof(SendNotification)),
            new(ArtifactKind.Reactor, FormerId, null))).ToArray();

        findings.Select(_ => _.CurrentId).ShouldContainOnly(CurrentId);
    }

    [Fact]
    public void should_not_duplicate_a_pair_or_reuse_either_id_for_a_guess()
    {
        var findings = ObserverIdentityDrift.Find([Stored(FormerId), Stored("Other.SendEmail")], Current(
            new(ArtifactKind.Reactor, "New.SendEmail", typeof(SendNotification)),
            new(ArtifactKind.Reactor, "Another.SendEmail", null))).ToArray();

        findings.Select(_ => (_.PreviousId, _.CurrentId)).ShouldContainOnly((FormerId, "New.SendEmail"), ("Other.SendEmail", "Another.SendEmail"));
    }

    [Theory]
    [InlineData("original.SendEmail", ObserverType.Reactor, ObserverOwner.Client, null)]
    [InlineData(FormerId, ObserverType.Reducer, ObserverOwner.Client, null)]
    [InlineData(FormerId, ObserverType.Reactor, ObserverOwner.Kernel, null)]
    [InlineData(FormerId, ObserverType.Reactor, ObserverOwner.Client, ObserverType.Reducer)]
    public void should_not_pair_without_an_eligible_former_definition_and_a_new_id(string storedId, ObserverType type, ObserverOwner owner, ObserverType? currentType)
    {
        var stored = new List<ObserverInformation> { Stored(storedId, type, owner) };
        if (currentType is { } otherKind)
        {
            stored.Add(Stored(CurrentId, otherKind));
        }

        ObserverIdentityDrift.Find(stored, Report(CurrentId)).ShouldBeEmpty();
    }

    static DiscoveryReport Report(string id) => Current(new DiscoveredArtifact(ArtifactKind.Reactor, id, typeof(SendNotification)));

    static DiscoveryReport Current(params DiscoveredArtifact[] artifacts) => new(true, artifacts.ToImmutableList());

    static ObserverInformation Stored(string id, ObserverType type = ObserverType.Reactor, ObserverOwner owner = ObserverOwner.Client) =>
        new() { Id = id, Type = type, Owner = owner };

    [FormerlyKnownAs(FormerId)]
    [FormerlyKnownAs(FormerId)]
    [FormerlyKnownAs("Original.SendLetter")]
    public class SendNotification;

    [FormerlyKnownAs(FormerId)]
    public class SendAlert;
}

// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationInbox;

public class when_two_source_events_are_appended : given.an_inbox
{
    FederatedEvent _first = null!;
    FederatedEvent _second = null!;

    void Establish()
    {
        _first = Federation.given.FakePull.Event(1).ToCore();
        _second = _first with { SequenceNumber = 2, Content = """{"value":2}""" };
    }

    async Task Because()
    {
        var inbox = CreateInbox();
        await inbox.Append(_binding, _binding.RemoteEventStore, _first);
        await inbox.Append(_binding, _binding.RemoteEventStore, _second);
    }

    [Fact] void should_use_different_publication_identities() => _publications.Select(_ => _.Id).Distinct().Count().ShouldEqual(2);
    [Fact] void should_use_different_fingerprints() => _publications.Select(_ => _.Fingerprint).Distinct().Count().ShouldEqual(2);
}

// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationInbox;

public class when_the_same_source_event_is_appended_twice : given.an_inbox
{
    const string ExpectedPublicationId = "796EAC9E6251CCD45DB378B92DFA83AEF2D0FD8666F93C8D11EB172F0DFD7B45";

    FederatedEvent _event = null!;
    string?[] _failures = null!;

    void Establish() => _event = Federation.given.FakePull.Event(1).ToCore();

    async Task Because()
    {
        var first = await CreateInbox().Append(_binding, _binding.RemoteEventStore, _event);
        _time.Advance(TimeSpan.FromSeconds(1));
        var second = await CreateInbox().Append(_binding, _binding.RemoteEventStore, _event with { CorrelationId = Guid.NewGuid().ToString() });
        _failures = [first, second];
    }

    [Fact] void should_succeed_on_both_attempts() => _failures.OfType<string>().ShouldBeEmpty();
    [Fact] void should_append_through_a_publication() => _publications.Count.ShouldEqual(2);
    [Fact] void should_use_the_same_publication_identity() => _publications.Select(_ => _.Id).Distinct().Count().ShouldEqual(1);
    [Fact] void should_use_the_same_fingerprint() => _publications.Select(_ => _.Fingerprint).Distinct().Count().ShouldEqual(1);
    [Fact] void should_keep_the_publication_identity_stable_across_instances() =>
        _publications.Select(_ => _.Id).ShouldEqual([ExpectedPublicationId, ExpectedPublicationId]);
}

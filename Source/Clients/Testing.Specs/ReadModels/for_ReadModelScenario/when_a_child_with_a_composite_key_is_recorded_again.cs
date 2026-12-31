// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Keys;
using Cratis.Chronicle.Projections.ModelBound;

namespace Cratis.Chronicle.Testing.ReadModels.for_ReadModelScenario;

public class when_a_child_with_a_composite_key_is_recorded_again : Specification
{
    static readonly WorkId _work = new(Guid.Parse("0c8f6f0e-3f0e-4a60-9c0e-0d6f6f2d5c11"));
    static readonly PullRequestOpened _first = new(7, "https://example.com/acme/web/pull/7", "acme", "web");
    static readonly PullRequestOpened _firstAtAnotherAddress = _first with { Url = "https://example.com/acme/web/pulls/7" };

    ReadModelScenario<TrackedWork> _scenario;

    void Establish() => _scenario = new();

    async Task Because() =>
        await _scenario.Given.ForEventSource(_work).Events(
            new WorkOpened("Implement"),
            _first,
            _firstAtAnotherAddress);

    void Destroy() => _scenario.Dispose();

    [Fact] void should_keep_one_child() => _scenario.InstanceForEventSourceId(_work)!.PullRequests.Count().ShouldEqual(1);
    [Fact] void should_update_the_child() => _scenario.InstanceForEventSourceId(_work)!.PullRequests.First().Url.ShouldEqual(_firstAtAnotherAddress.Url);

    public record WorkId(Guid Value) : EventSourceId<Guid>(Value);

    public record PullRequestNumber(int Value) : ConceptAs<int>(Value)
    {
        public static implicit operator PullRequestNumber(int value) => new(value);
    }

    public record PullRequestUrl(string Value) : ConceptAs<string>(Value)
    {
        public static implicit operator PullRequestUrl(string value) => new(value);
    }

    public record OwnerName(string Value) : ConceptAs<string>(Value)
    {
        public static implicit operator OwnerName(string value) => new(value);
    }

    public record RepositoryName(string Value) : ConceptAs<string>(Value)
    {
        public static implicit operator RepositoryName(string value) => new(value);
    }

    [EventType]
    public record WorkOpened(string Purpose);

    [EventType]
    public record PullRequestOpened(PullRequestNumber Number, PullRequestUrl Url, OwnerName Owner, RepositoryName Repository);

    public record PullRequestIdentity(OwnerName Owner, RepositoryName Repository, PullRequestNumber Number);

    public record OpenedPullRequest([Key] PullRequestIdentity PullRequestKey, OwnerName Owner, RepositoryName Repository, PullRequestNumber Number, PullRequestUrl Url);

    [FromEvent<WorkOpened>]
    public record TrackedWork(
        WorkId Id,
        [ChildrenFrom<PullRequestOpened>(CompositeKey = new[] { nameof(PullRequestOpened.Owner), nameof(PullRequestOpened.Repository), nameof(PullRequestOpened.Number) })]
        IEnumerable<OpenedPullRequest> PullRequests);
}

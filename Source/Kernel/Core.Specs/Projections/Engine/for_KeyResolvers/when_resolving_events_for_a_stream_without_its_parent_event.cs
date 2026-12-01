// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers;

/// <summary>
/// An activity read model collects steps for every stream that produces one of its events, including streams whose
/// registering event never occurs. Handling each such event used to scan a window of the stream's history that grew
/// with every event, and to look the composite step key up as though it were an event source. The cost of handling
/// an event must not depend on how many events the stream already holds.
/// </summary>
public class when_resolving_events_for_a_stream_without_its_parent_event : given.an_issue_activity_shaped_projection
{
    const int EventCount = 40;
    const string Stream = "post-1";

    readonly List<(KeyResolverResult Result, int Calls)> _outcomes = [];

    async Task Because()
    {
        for (ulong i = 0; i < EventCount; i++)
        {
            await Append(i, _classified, Stream, new { });
        }

        for (ulong i = 0; i < EventCount; i++)
        {
            var before = Snapshot();
            var result = await _resolveFromEventSource(_storage, _sink, await _inner.GetEventAt(i));
            _outcomes.Add((result, StorageCallsSince(before)));
        }
    }

    [Fact] void should_defer_every_event_until_its_parent_exists() => _outcomes.TrueForAll(_ => _.Result is DeferredKey).ShouldBeTrue();
    [Fact] void should_never_read_more_than_the_creation_event_itself() => _rangeWidths.Max().ShouldEqual(0UL);
    [Fact] void should_use_the_same_number_of_reads_for_the_last_event_as_for_the_second() => _outcomes[^1].Calls.ShouldEqual(_outcomes[1].Calls);
    [Fact] void should_only_look_up_the_stream_as_an_event_source() => _headSources.Distinct().Single().ShouldEqual(Stream);
    [Fact] void should_not_warn() => _logger.Entries.Count(_ => _.Level == LogLevel.Warning).ShouldEqual(0);
}

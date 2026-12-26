// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.EventSequences.Copy.for_CopyEventSourceEventsStep;

public class when_the_source_read_is_cancelled_between_batches : given.the_job_step
{
    readonly CancellationTokenSource _cancel = new();

    void Establish()
    {
        var cursor = Substitute.For<IEventCursor>();
        cursor.Current.Returns(SourceEvents());
        cursor.MoveNext().Returns(_ => Task.FromResult(true), async _ =>
        {
            await _cancel.CancelAsync();
            return false;
        });
        _sequenceStorage.Configure().GetFromSequenceNumber(EventSequenceNumber.First, eventSourceId: _sourceId, cancellationToken: _cancel.Token).Returns(cursor);
    }

    async Task Because() => await Perform(_cancel.Token);

    void Destroy() => _cancel.Dispose();

    [Fact] void should_cancel_the_copy() => _result.Match(result => result.TryGetError(out var error) && error.Cancelled, _ => false).ShouldBeTrue();
    [Fact] void should_not_append_the_partial_batch() => _appended.ShouldBeEmpty();
}

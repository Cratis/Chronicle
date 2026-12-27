// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.EventSequences.Copy.for_CopyEventSourceEventsStep;

public class when_the_system_type_preflight_is_cancelled : given.the_job_step
{
    readonly CancellationTokenSource _cancel = new();

    protected override EventSequenceId Destination => EventSequenceId.System;

    void Establish()
    {
        var cursor = Substitute.For<IEventCursor>();
        cursor.Current.Returns(SourceEvents());
        cursor.MoveNext().Returns(_ => Task.FromResult(true), async _ =>
        {
            await _cancel.CancelAsync();
            return false;
        });
        _sequenceStorage.Configure().GetRange(EventSequenceNumber.First, 150, _sourceId, cancellationToken: _cancel.Token).Returns(cursor);
    }

    async Task Because() => await Perform(_cancel.Token);

    void Destroy() => _cancel.Dispose();

    [Fact] async Task should_not_reopen_the_source_for_copying() => await _sequenceStorage.Received(1).GetRange(EventSequenceNumber.First, 150, _sourceId, cancellationToken: _cancel.Token);
}

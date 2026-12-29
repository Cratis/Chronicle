// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim.given;

internal sealed class a_legacy_sink_recording_writes : for_ISink.given.a_legacy_sink, ISink
{
    internal bool Buffered { get; private set; }

    internal bool Immediate { get; private set; }

    Task<SinkWriteResult> ISink.ApplyChangesWithResult(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode)
    {
        Buffered = true;
        return Task.FromResult(SinkWriteResult.Applied([]));
    }

    Task<SinkWriteResult> ISink.ApplyChangesImmediatelyWithResult(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode)
    {
        Immediate = true;
        return Task.FromResult(SinkWriteResult.Applied([]));
    }
}

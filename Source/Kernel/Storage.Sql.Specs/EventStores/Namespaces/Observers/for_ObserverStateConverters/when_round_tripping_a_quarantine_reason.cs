// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateConverters;

public class when_round_tripping_a_quarantine_reason : Specification
{
    readonly Guid _episode = Guid.NewGuid();
    Observation.ObserverState _state;

    void Because() => _state = new Observation.ObserverState
    {
        Identifier = "observer",
        QuarantineReason = ObserverQuarantineReason.CursorAheadOfTail,
        QuarantineReasonEpisodeId = _episode
    }.ToSql().ToKernel();

    [Fact] void should_preserve_the_quarantine_reason() => _state.QuarantineReason.ShouldEqual(ObserverQuarantineReason.CursorAheadOfTail);
    [Fact] void should_keep_the_episode_the_reason_was_recorded_for() => _state.QuarantineReasonEpisodeId.ShouldEqual((Guid?)_episode);
}

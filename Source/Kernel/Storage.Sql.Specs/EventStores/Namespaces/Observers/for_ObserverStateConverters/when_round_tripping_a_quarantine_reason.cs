// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateConverters;

public class when_round_tripping_a_quarantine_reason : Specification
{
    ObserverQuarantineReason _reason;

    void Because() => _reason = new Observation.ObserverState
    {
        Identifier = "observer",
        QuarantineReason = ObserverQuarantineReason.CursorAheadOfTail
    }.ToSql().ToKernel().QuarantineReason;

    [Fact] void should_preserve_the_quarantine_reason() => _reason.ShouldEqual(ObserverQuarantineReason.CursorAheadOfTail);
}

// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Storage.Observation.for_ObserverStateSaveResolution.when_resolving;

public class and_the_record_is_missing : Specification
{
    readonly ObserverStateRevision _expected = ObserverStateRevision.New();
    readonly ObserverStateRevision _proposed = ObserverStateRevision.New();
    ObserverStateSaveResult? _result;

    void Because() => _result = ObserverStateSaveResolution.Resolve(null, ObserverStateRevision.Absent, EventSequenceId.Log, _expected, _proposed);

    [Fact] void should_resolve_the_save() => _result.ShouldEqual(ObserverStateSaveResult.Conflict);
}

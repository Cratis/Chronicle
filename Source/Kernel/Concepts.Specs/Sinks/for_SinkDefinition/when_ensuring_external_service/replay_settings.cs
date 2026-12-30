// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Sinks.for_SinkDefinition.when_ensuring_external_service;

public class replay_settings : Specification
{
    ExternalServiceSinkConfiguration _default;
    ExternalServiceSinkConfiguration _allowed;
    ExternalServiceSinkConfiguration _none;

    void Because()
    {
        _default = new("CustomersApi", "Put");
        _allowed = new("CustomersApi", "Put", Replay: ExternalServiceReplay.Allowed);
        _none = new("CustomersApi", "Put", Replay: ExternalServiceReplay.None);
    }

    [Fact] void should_derive_replay_by_default() => _default.Replay.ShouldEqual(ExternalServiceReplay.Derived);
    [Fact] void should_be_replayable_when_allowed() => _allowed.IsReplayable.ShouldBeTrue();
    [Fact] void should_not_be_replayable_when_none() => _none.IsReplayable.ShouldBeFalse();
}

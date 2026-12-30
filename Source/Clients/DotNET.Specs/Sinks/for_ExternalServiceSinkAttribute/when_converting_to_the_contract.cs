// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSinkAttribute;

public class when_converting_to_the_contract : Specification
{
    Contracts.Sinks.ExternalServiceSinkConfiguration _unstated;
    Contracts.Sinks.ExternalServiceSinkConfiguration _allowed;
    Contracts.Sinks.ExternalServiceSinkConfiguration _none;

    void Because()
    {
        _unstated = new ExternalServiceSinkAttribute("CustomersApi", "Put").ToContract();
        _allowed = new ExternalServiceSinkAttribute("CustomersApi", "Put") { Replay = ExternalServiceReplay.Allowed }.ToContract();
        _none = new ExternalServiceSinkAttribute("CustomersApi", "Put") { Replay = ExternalServiceReplay.None }.ToContract();
    }

    [Fact] void should_derive_replay_when_it_is_not_stated() => _unstated.Replay.ShouldEqual(Contracts.Sinks.ExternalServiceReplay.Derived);
    [Fact] void should_send_an_explicit_allowed_as_allowed() => _allowed.Replay.ShouldEqual(Contracts.Sinks.ExternalServiceReplay.Allowed);
    [Fact] void should_send_none_as_disallowed() => _none.Replay.ShouldEqual(Contracts.Sinks.ExternalServiceReplay.Disallowed);
}

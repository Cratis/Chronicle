// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_SerializedMessages;

public class when_publishing_with_admission : Specification
{
    readonly List<string> _received = [];
    SerializedMessages<string> _messages;
    bool _admittedInsideTheLock;

    void Establish()
    {
        _messages = new("initial");
        _messages.Messages.Subscribe(_received.Add);
    }

    void Because()
    {
        _messages.Publish("refused", () => false);
        _messages.Publish("admitted", () =>
        {
            _admittedInsideTheLock = true;
            return true;
        });
    }

    void Destroy() => _messages.Dispose();

    [Fact] void should_only_send_the_admitted_message() => _received.ShouldEqual(["initial", "admitted"]);

    [Fact] void should_ask_for_admission_when_sending() => _admittedInsideTheLock.ShouldBeTrue();
}

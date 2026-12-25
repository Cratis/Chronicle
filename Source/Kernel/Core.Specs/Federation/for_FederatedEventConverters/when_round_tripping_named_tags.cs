// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ProtoBuf;

namespace Cratis.Chronicle.Federation.for_FederatedEventConverters;

public class when_round_tripping_named_tags : Specification
{
    FederatedEvent _result = null!;
    FederatedEvent _fromAPeerThatPredatesNamedTags = null!;

    void Establish() { }

    void Because()
    {
        var original = given.FakePull.Event(7).ToCore() with { NamedTags = [new("audience", "lobby-a"), new("from", "operator")] };
        using var stream = new MemoryStream();
        Serializer.Serialize(stream, original.ToContract());
        stream.Position = 0;
        _result = Serializer.Deserialize<Contracts.Federation.FederatedEvent>(stream).ToCore();

        var old = given.FakePull.Event(8);
        old.NamedTags = null;
        _fromAPeerThatPredatesNamedTags = old.ToCore();
    }

    [Fact] void should_carry_the_named_tags_over_the_wire() => _result.NamedTags!.Select(_ => (_.Name, _.Value)).ShouldContainOnly(("audience", "lobby-a"), ("from", "operator"));
    [Fact] void should_see_none_from_a_peer_that_predates_the_field() => _fromAPeerThatPredatesNamedTags.NamedTags.ShouldBeEmpty();
}

// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationInbox;

public class when_an_event_carries_named_tags : given.an_inbox
{
    FederatedEvent _tagged = null!;
    FederatedEvent _untagged = null!;

    void Establish()
    {
        _tagged = Federation.given.FakePull.Event(1).ToCore() with { NamedTags = [new("audience", "lobby-a"), new("from", "operator")] };
        _untagged = Federation.given.FakePull.Event(2).ToCore();
    }

    async Task Because()
    {
        await CreateInbox().Append(_binding, _binding.RemoteEventStore, _tagged);
        await CreateInbox().Append(_binding, _binding.RemoteEventStore, _untagged);
    }

    [Fact]
    void should_keep_the_named_tags_on_the_appended_event() =>
        _appended[0].NamedTags.Select(_ => (_.Name.Value, _.Value)).ShouldContainOnly(("audience", "lobby-a"), ("from", "operator"));

    [Fact] void should_append_an_event_without_named_tags_without_any() => _appended[1].NamedTags.ShouldBeEmpty();
}

// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Webhooks.for_OAuthClient.when_caching;

public class after_the_discovery_lifetime : given.a_controlled_oauth_client
{
    AccessTokenInfo _second;

    void Establish()
    {
        _endpoint.Responses.Enqueue(() => Task.FromResult(Discovery("https://authority.example/token")));
        _endpoint.Responses.Enqueue(() => Task.FromResult(Token(7200)));
        _endpoint.Responses.Enqueue(() => Task.FromResult(Discovery("https://authority.example/v2/token")));
        _endpoint.Responses.Enqueue(() => Task.FromResult(Token(7200)));
    }

    async Task Because()
    {
        await _client.AcquireToken(_authorization);
        _clock.Now += OAuthClient.DiscoveryLifetime + TimeSpan.FromSeconds(1);
        _second = await _client.AcquireToken(_authorization);
    }

    [Fact] void should_discover_again() => _calls.Count(_ => _ == "send:https://authority.example/.well-known/openid-configuration").ShouldEqual(2);
    [Fact] void should_validate_the_replacement_endpoint() => _calls.ShouldContain("validate:https://authority.example/v2/token");
    [Fact] void should_use_the_replacement_endpoint() => _calls.ShouldContain("send:https://authority.example/v2/token");
    [Fact] void should_return_a_token() => _second.AccessToken.ShouldEqual("token");
}

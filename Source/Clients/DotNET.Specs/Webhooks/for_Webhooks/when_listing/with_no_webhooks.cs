// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.Webhooks;
using Cratis.Chronicle.Contracts.Queries;

namespace Cratis.Chronicle.Specs.Webhooks.for_Webhooks.when_listing;

public class with_no_webhooks : given.webhook_query_responses
{
    IEnumerable<Chronicle.Webhooks.WebhookDefinition> _result;

    void Establish() => _service.GetWebhooks(Arg.Any<GetWebhooksRequest>())
        .Returns(new QueryResult<IEnumerable<WebhookDetailsResponse>>());

    async Task Because() => _result = await _webhooks.GetAll();

    [Fact] void should_return_no_webhooks() => _result.ShouldBeEmpty();
}

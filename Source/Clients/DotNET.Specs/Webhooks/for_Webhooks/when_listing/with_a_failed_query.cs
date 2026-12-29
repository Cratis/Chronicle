// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.Webhooks;
using Cratis.Chronicle.Contracts.Queries;

namespace Cratis.Chronicle.Specs.Webhooks.for_Webhooks.when_listing;

public class with_a_failed_query : given.webhook_query_responses
{
    const string Reason = "The webhook definitions could not be read.";
    Exception _error;

    void Establish() => _service.GetWebhooks(Arg.Any<GetWebhooksRequest>())
        .Returns(new QueryResult<IEnumerable<WebhookDetailsResponse>> { ExceptionMessages = [Reason] });

    async Task Because() => _error = await Catch.Exception(_webhooks.GetAll);

    [Fact] void should_report_the_query_failure() => _error.ShouldBeOfExactType<QueryFailed>();
    [Fact] void should_preserve_the_kernel_reason() => ((QueryFailed)_error).ExceptionMessages.Single().ShouldEqual(Reason);
}

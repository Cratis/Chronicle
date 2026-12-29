// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Observation.Webhooks.Validation;

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookValidationHandler.when_sending;

public class and_an_approved_host_is_called_over_http1 : given.a_validation_handler
{
    void Establish()
    {
        Configure(new()
        {
            Validation = WebhookValidationMode.BlockLocalAddresses,
            AllowedHosts = ["receiver.internal"]
        });
        CreateClient("https://receiver.internal");
    }

    Task Because() => Send();

    [Fact] void should_send_the_request() => _transport.Calls.ShouldEqual(1);
    [Fact] void should_use_http11() => _transport.Version.ShouldEqual(HttpVersion.Version11);
    [Fact] void should_keep_the_version_exact() => _transport.VersionPolicy.ShouldEqual(HttpVersionPolicy.RequestVersionExact);
    [Fact] void should_ask_for_the_connection_to_be_closed() => _transport.ConnectionClose.ShouldEqual(true);
}

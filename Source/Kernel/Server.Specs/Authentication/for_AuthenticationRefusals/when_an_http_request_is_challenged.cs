// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.Authentication.for_AuthenticationRefusals;

public class when_an_http_request_is_challenged : given.an_external_authority
{
    async Task Because() => await Refuse(grpc: false);

    [Fact] void should_not_log_a_warning() => Warnings.ShouldBeEmpty();
}

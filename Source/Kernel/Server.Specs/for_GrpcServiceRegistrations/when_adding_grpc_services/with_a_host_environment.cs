// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Server.for_GrpcServiceRegistrations.when_adding_grpc_services;

public class with_a_host_environment : Specification
{
    [Theory]
    [InlineData("Development", true)]
    [InlineData("Staging", false)]
    [InlineData("Production", false)]
    [InlineData(null, false)]
    public void should_enable_details_only_in_development(string? environment, bool expected) =>
        given.the_grpc_options.For(new ChronicleOptions(), environment).EnableDetailedErrors.ShouldEqual<bool?>(expected);
}

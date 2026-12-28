// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_listing;

public class the_instances : given.a_sink
{
    Exception _result;

    async Task Because() => _result = await Catch.Exception(() => _sink.GetInstances());

    [Fact] void should_refuse_clearly() => _result.ShouldBeOfExactType<NotSupportedException>();
    [Fact] void should_name_the_service() => _result.Message.ShouldContain(Service);
}

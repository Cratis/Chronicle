// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Services.Compliance.for_ComplianceService.when_releasing_many;

public class and_the_schema_is_invalid_json : given.a_compliance_service
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_return_an_error_for_every_item(bool strict)
    {
        var response = await service.ReleaseMany(new()
        {
            EventStore = request.EventStore,
            Namespace = request.Namespace,
            Schema = "{",
            Strict = strict,
            Items =
            [
                new() { Subject = request.Subject, Payload = request.Payload },
                new() { Subject = request.Subject, Payload = request.Payload }
            ]
        });

        response.Results.Select(item => (item.HasError, item.Strict, item.Payload)).ShouldEqual([(true, strict, string.Empty), (true, strict, string.Empty)]);
    }
}

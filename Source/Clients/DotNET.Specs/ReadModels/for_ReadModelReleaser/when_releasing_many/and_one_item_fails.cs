// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Contracts.Compliance;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReleaser.when_releasing_many;

public class and_one_item_fails : given.a_read_model_releaser
{
    readonly Customer[] _customers = [new(Guid.NewGuid(), "cipher-1"), new(Guid.NewGuid(), "cipher-2"), new(Guid.NewGuid(), "cipher-3")];
    Customer[] _released;

    void Establish()
    {
        GivenSchemaFor<Customer>();
        _compliance.Configure().ReleaseMany(Arg.Any<ReleaseManyRequest>()).Returns(new ReleaseManyResponse
        {
            Results =
            [
                new() { Payload = JsonSerializer.Serialize(_customers[0] with { Email = "first@example.test" }) },
                new() { HasError = true },
                new() { Payload = JsonSerializer.Serialize(_customers[2] with { Email = "third@example.test" }) }
            ]
        });
    }

    async Task Because() => _released = (await _releaser.Release<Customer>(_customers)).ToArray();

    [Fact] void should_keep_the_original_instance_at_the_failed_position() => ReferenceEquals(_released[1], _customers[1]).ShouldBeTrue();

    [Fact] void should_release_the_other_instances_in_order() => _released.Select(customer => customer.Email).ShouldEqual(["first@example.test", "cipher-2", "third@example.test"]);
}

// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Contracts.Compliance;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReleaser.when_releasing_many;

public class and_the_kernel_does_not_support_batches : given.a_read_model_releaser
{
    readonly Customer[] _customers = [new(Guid.NewGuid(), "cipher-1"), new(Guid.NewGuid(), "cipher-2"), new(Guid.NewGuid(), "cipher-3")];
    IEnumerable<Customer> _first;
    IEnumerable<Customer> _second;

    void Establish()
    {
        GivenSchemaFor<Customer>();
        _compliance.Release(Arg.Any<ReleaseRequest>()).Returns(call =>
        {
            var subject = call.Arg<ReleaseRequest>().Subject;
            return new ReleaseResponse { Payload = JsonSerializer.Serialize(new Customer(Guid.Parse(subject), $"{subject}@example.test")) };
        });
    }

    async Task Because()
    {
        _first = await _releaser.Release<Customer>(_customers);
        _second = await _releaser.Release<Customer>(_customers);
    }

    [Fact] async Task should_only_probe_the_batch_rpc_once() => await _compliance.Received(1).ReleaseMany(Arg.Any<ReleaseManyRequest>());

    [Fact] async Task should_release_each_instance_individually_in_both_windows() => await _compliance.Received(6).Release(Arg.Any<ReleaseRequest>());

    [Fact] void should_return_released_instances_in_order() => _first.ShouldEqual(_customers.Select(customer => customer with { Email = $"{customer.Id}@example.test" }));

    [Fact] void should_release_the_next_window_the_same_way() => _second.ShouldEqual(_first);
}

// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Contracts.Compliance;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReleaser.when_releasing_many;

public class and_the_kernel_supports_batches : given.a_read_model_releaser
{
    readonly Customer[] _customers = [new(Guid.NewGuid(), "cipher-1"), new(Guid.NewGuid(), "cipher-2"), new(Guid.NewGuid(), "cipher-3")];
    IEnumerable<Customer> _released;

    void Establish()
    {
        GivenSchemaFor<Customer>();
        _compliance.Configure().ReleaseMany(Arg.Any<ReleaseManyRequest>()).Returns(call => new ReleaseManyResponse
        {
            Results = call.Arg<ReleaseManyRequest>().Items.Select(item =>
                new ReleaseResponse { Payload = JsonSerializer.Serialize(new Customer(Guid.Parse(item.Subject), $"{item.Subject}@example.test")) }).ToArray()
        });
    }

    async Task Because() => _released = await _releaser.Release<Customer>(_customers);

    [Fact]
    async Task should_send_all_three_subjects_in_order_in_one_call()
    {
        await _compliance.Received(1).ReleaseMany(Arg.Any<ReleaseManyRequest>());
        await _compliance.Received().ReleaseMany(Arg.Is<ReleaseManyRequest>(request =>
            request.Items.Select(item => item.Subject).SequenceEqual(_customers.Select(customer => customer.Id.ToString()))));
    }

    [Fact] async Task should_not_use_the_single_item_rpc() => await _compliance.DidNotReceive().Release(Arg.Any<ReleaseRequest>());

    [Fact] void should_return_released_instances_in_order() => _released.ShouldEqual(_customers.Select(customer => customer with { Email = $"{customer.Id}@example.test" }));
}

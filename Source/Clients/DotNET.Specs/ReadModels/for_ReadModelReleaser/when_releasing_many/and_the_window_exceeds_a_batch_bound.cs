// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Compliance;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReleaser.when_releasing_many;

[PerFactSpecificationLifecycle]
public class and_the_window_exceeds_a_batch_bound : given.a_read_model_releaser
{
    readonly List<int> _batchSizes = [];

    void Establish()
    {
        GivenSchemaFor<Customer>();
        _compliance.Configure().ReleaseMany(Arg.Any<ReleaseManyRequest>()).Returns(call =>
        {
            var items = call.Arg<ReleaseManyRequest>().Items;
            _batchSizes.Add(items.Count);
            return new ReleaseManyResponse { Results = items.Select(item => new ReleaseResponse { Payload = item.Payload }).ToArray() };
        });
    }

    [Theory]
    [InlineData(101, 1, 100, 1)]
    [InlineData(3, (2 * 1024 * 1024) - 1000, 2, 1)]
    [InlineData(2, (4 * 1024 * 1024) + 1, 1, 1)]
    public async Task should_split_at_the_item_or_payload_byte_bound(int count, int size, int firstBatch, int secondBatch)
    {
        var payload = new string('x', size);
        var instances = Enumerable.Range(0, count).Select(_ => new Customer(Guid.NewGuid(), payload)).ToArray();

        var released = await _releaser.Release<Customer>(instances);

        _batchSizes.ShouldEqual([firstBatch, secondBatch]);
        released.Select(instance => instance.Id).ShouldEqual(instances.Select(instance => instance.Id));
    }
}

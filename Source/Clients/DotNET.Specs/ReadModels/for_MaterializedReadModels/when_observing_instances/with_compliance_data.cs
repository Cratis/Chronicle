// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using Cratis.Chronicle.Contracts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_MaterializedReadModels.when_observing_instances;

[PerFactSpecificationLifecycle]
public class with_compliance_data : for_ReadModels.given.a_read_model_with_compliance_data
{
    void Establish()
    {
        ObserveInstancesResponse[] pages =
        [
            new() { Instances = [FirstInstance], ReleasedByKernel = [true] },
            new() { Instances = [SecondInstance], ReleasedByKernel = [true] }
        ];
        var materialized = Substitute.For<Contracts.ReadModels.IMaterializedReadModels>();
        materialized.ObserveInstances(Arg.Any<ObserveInstancesRequest>()).Returns(pages.ToObservable());
        _services.MaterializedReadModels.Returns(materialized);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_emit_the_values_released_by_the_kernel_in_order_without_calling_compliance(bool reducerBacked)
    {
        UseBackingObserver(reducerBacked);

        var pages = await _readModels.Materialized.ObserveInstances<Employee>()
            .ToList().ToTask().WaitAsync(TimeSpan.FromSeconds(10));

        pages.Select(page => page.Single().Name).ToArray().ShouldEqual(new[] { "Released One", "Released Two" });
        _compliance.ReceivedCalls().ShouldBeEmpty();
    }
}

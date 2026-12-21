// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_MaterializedReadModels.when_getting_instances;

[PerFactSpecificationLifecycle]
public class with_compliance_data : for_ReadModels.given.a_read_model_with_compliance_data
{
    void Establish()
    {
        var materialized = Substitute.For<Contracts.ReadModels.IMaterializedReadModels>();
        materialized.GetInstances(Arg.Any<GetInstancesRequest>()).Returns(new GetInstancesResponse
        {
            ReleasedByKernel = [true, true],
            Instances = [FirstInstance, SecondInstance],
            TotalCount = 2
        });
        _services.MaterializedReadModels.Returns(materialized);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_return_the_values_released_by_the_kernel_without_calling_compliance(bool reducerBacked)
    {
        UseBackingObserver(reducerBacked);

        var instances = await _readModels.Materialized.GetInstances<Employee>();

        instances.Select(instance => instance.Name).ToArray().ShouldEqual(new[] { "Released One", "Released Two" });
        _compliance.ReceivedCalls().ShouldBeEmpty();
    }
}

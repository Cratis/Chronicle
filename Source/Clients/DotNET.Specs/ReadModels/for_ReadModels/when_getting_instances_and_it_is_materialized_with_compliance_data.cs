// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModels;

[PerFactSpecificationLifecycle]
public class when_getting_instances_and_it_is_materialized_with_compliance_data : given.a_read_model_with_compliance_data
{
    void Establish()
    {
        var readModelsService = Substitute.For<Contracts.ReadModels.IReadModels>();
        readModelsService.GetAllInstances(Arg.Any<GetAllInstancesRequest>()).Returns(new GetAllInstancesResponse
        {
            ReleasedByKernel = [true, true],
            Instances = [FirstInstance, SecondInstance]
        });
        _services.ReadModels.Returns(readModelsService);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_return_the_values_released_by_the_kernel_without_calling_compliance(bool reducerBacked)
    {
        UseBackingObserver(reducerBacked);

        var instances = await _readModels.GetInstances<Employee>();

        instances.Select(instance => instance.Name).ToArray().ShouldEqual(new[] { "Released One", "Released Two" });
        _compliance.ReceivedCalls().ShouldBeEmpty();
    }
}

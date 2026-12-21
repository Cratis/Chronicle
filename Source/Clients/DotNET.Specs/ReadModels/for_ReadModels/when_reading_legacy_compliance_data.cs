// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using System.Text.Json;
using Cratis.Chronicle.Contracts.Compliance;
using Cratis.Chronicle.Contracts.ReadModels;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.ReadModels.for_ReadModels;

[PerFactSpecificationLifecycle]
public class when_reading_legacy_compliance_data : given.a_read_model_with_compliance_data
{
    const string LegacyRow = """{"Id":"legacy","Name":"ciphertext"}""";
    const string ReleasedLegacyRow = """{"Id":"legacy","Name":"Released legacy value"}""";

    void Establish() => _compliance.Configure().ReleaseMany(Arg.Is<ReleaseManyRequest>(request =>
            request.Items.Count == 1 && request.Items[0].Subject == "legacy" &&
            JsonSerializer.Deserialize<Employee>(request.Items[0].Payload, (JsonSerializerOptions?)null) == new Employee("legacy", "ciphertext")))
        .Returns(new ReleaseManyResponse { Results = [new() { Payload = ReleasedLegacyRow }] });

    [Theory]
    [InlineData("materialized get", false)]
    [InlineData("materialized observe", false)]
    [InlineData("get all", false)]
    [InlineData("get all", true)]
    public async Task should_release_the_legacy_row_by_id_without_releasing_flagged_rows(string route, bool olderKernel)
    {
        UseBackingObserver(reducerBacked: false);
        var rows = olderKernel ? new[] { LegacyRow } : [LegacyRow, SecondInstance];
        IList<bool> releasedByKernel = olderKernel ? [] : [false, true];
        ArrangeResponses(rows, releasedByKernel);

        var result = await Read(route);

        var expected = olderKernel ? new[] { "Released legacy value" } : ["Released legacy value", "Released Two"];
        result.Select(row => row.Name).ToArray().ShouldEqual(expected);
        _compliance.ReceivedCalls().Count().ShouldEqual(1);
    }

    [Theory]
    [InlineData("materialized get")]
    [InlineData("materialized observe")]
    [InlineData("get all")]
    public async Task should_deliver_malformed_json_as_a_read_error(string route)
    {
        UseBackingObserver(reducerBacked: false);
        ArrangeResponses(["{"], [true]);

        var error = await Catch.Exception(() => Read(route));

        (error is JsonException).ShouldBeTrue();
    }

    void ArrangeResponses(IList<string> rows, IList<bool> releasedByKernel)
    {
        var materialized = Substitute.For<Contracts.ReadModels.IMaterializedReadModels>();
        materialized.GetInstances(Arg.Any<GetInstancesRequest>()).Returns(new GetInstancesResponse
        {
            Instances = rows,
            ReleasedByKernel = releasedByKernel,
            TotalCount = rows.Count
        });
        materialized.ObserveInstances(Arg.Any<ObserveInstancesRequest>()).Returns(Observable.Return(new ObserveInstancesResponse
        {
            Instances = rows,
            ReleasedByKernel = releasedByKernel,
            TotalCount = rows.Count
        }));
        _services.MaterializedReadModels.Returns(materialized);

        var readModels = Substitute.For<Contracts.ReadModels.IReadModels>();
        var response = new GetAllInstancesResponse { Instances = rows };
        if (releasedByKernel.Count > 0)
        {
            response.ReleasedByKernel = releasedByKernel;
        }

        readModels.GetAllInstances(Arg.Any<GetAllInstancesRequest>()).Returns(response);
        _services.ReadModels.Returns(readModels);
    }

    Task<IEnumerable<Employee>> Read(string route) => route switch
    {
        "materialized get" => _readModels.Materialized.GetInstances<Employee>(),
        "materialized observe" => _readModels.Materialized.ObserveInstances<Employee>().SingleAsync().ToTask().WaitAsync(TimeSpan.FromSeconds(10)),
        "get all" => _readModels.GetInstances<Employee>(),
        _ => throw new ArgumentOutOfRangeException(nameof(route))
    };
}

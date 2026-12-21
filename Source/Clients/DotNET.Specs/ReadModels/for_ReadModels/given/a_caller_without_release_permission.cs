// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Contracts.Compliance;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Reducers;
using Cratis.Chronicle.Schemas;
using Grpc.Core;

namespace Cratis.Chronicle.ReadModels.for_ReadModels.given;

public class a_caller_without_release_permission : all_dependencies
{
    protected const string FirstInstance = """{"Id":"first","Name":"Released One"}""";
    protected const string SecondInstance = """{"Id":"second","Name":"Released Two"}""";

    protected ICompliance _compliance;

    protected record Employee(string Id, [property: PII] string Name);

    protected void UseBackingObserver(bool reducerBacked)
    {
        _projections.HasFor(Arg.Is<Type>(type => type == typeof(Employee))).Returns(!reducerBacked);
        _reducers.HasFor(Arg.Is<Type>(type => type == typeof(Employee))).Returns(reducerBacked);
        if (reducerBacked)
        {
            var handler = Substitute.For<IReducerHandler>();
            handler.EventSequenceId.Returns(EventSequenceId.Log);
            _reducers.GetHandlerForReadModelType(typeof(Employee)).Returns(handler);
        }
    }

    void Establish()
    {
        var schema = new JsonSchema();
        schema.ExtensionData[ComplianceJsonSchemaExtensions.ComplianceKey] = new List<ComplianceSchemaMetadata> { new("PII", "{}") };
        _schemaGenerator.GenerateForReadModel(Arg.Is<Type>(type => type == typeof(Employee))).Returns(schema);

        var denied = new RpcException(new Status(StatusCode.PermissionDenied, string.Empty));
        _compliance = Substitute.For<ICompliance>();
        _services.Compliance.Returns(_compliance);
        _compliance.ReleaseMany(Arg.Any<ReleaseManyRequest>()).Returns(Task.FromException<ReleaseManyResponse>(denied));
        _compliance.Release(Arg.Any<ReleaseRequest>()).Returns(Task.FromException<ReleaseResponse>(denied));
    }
}

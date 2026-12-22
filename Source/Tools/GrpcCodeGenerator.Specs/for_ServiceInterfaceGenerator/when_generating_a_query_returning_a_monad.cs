// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Monads;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Chronicle.Tools.GrpcCodeGenerator.for_ServiceInterfaceGenerator;

public class when_generating_a_query_returning_a_monad : given.a_generated_service_interface_with_output_dir
{
    public record Model(int Id)
    {
        public static Task<Result<int, string>> Read() => throw new NotImplementedException();
    }

    void Establish()
    {
        _serviceDefinition = new("Monads", "TestAssembly.Monads");
        _serviceDefinition.Queries.Add(new(typeof(Model), [new(typeof(Model).GetMethod(nameof(Model.Read))!)]));
    }

    void Because() => _generatedCode = _generator.Generate(_serviceDefinition, _outputDir);

    [Fact] void should_use_the_success_value_as_the_response_payload() =>
        CSharpSyntaxTree.ParseText(_generatedCode).GetRoot().DescendantNodes()
            .OfType<MethodDeclarationSyntax>().Single().ReturnType.ToString().ShouldEqual("Task<QueryResult<int>>");
}

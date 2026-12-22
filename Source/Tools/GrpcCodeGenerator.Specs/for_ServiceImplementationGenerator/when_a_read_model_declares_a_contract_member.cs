// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using TestAssembly.ContractMembers;

namespace Cratis.Chronicle.Tools.GrpcCodeGenerator.for_ServiceImplementationGenerator;

public class when_a_read_model_declares_a_contract_member : given.a_generated_service
{
    IReadOnlyDictionary<string, int> _indexes = null!;
    string _implementation = string.Empty;

    void Establish()
    {
        _serviceDefinition = new ServiceDefinition("ContractMembers", "TestAssembly.ContractMembers");
        _serviceDefinition.Queries.Add(new QueryDefinition(typeof(ReadModelWithContractMember), [new QueryMethodDefinition(typeof(ReadModelWithContractMember).GetMethod(nameof(ReadModelWithContractMember.ForStore))!)]));
    }

    void Because()
    {
        _contractCode = new ServiceInterfaceGenerator(0, ContractsNamespace).Generate(_serviceDefinition, _outputDirectory);
        _indexes = ProtoMemberIndexReader.ReadExistingIndexesFromSource(_contractCode, "ReadModelWithContractMemberResponse");
        _implementation = File.ReadAllText(new ServiceImplementationGenerator(0, ContractsNamespace, ImplementationsNamespace).Generate(_serviceDefinition, _outputDirectory).Path);
    }

    [Fact] void should_number_the_member_after_the_constructor_parameters() => _indexes["Withheld"].ShouldEqual(2);
    [Fact] void should_leave_other_properties_out_of_the_message() => _indexes.Keys.ShouldContainOnly("Name", "Withheld");
    [Fact] void should_map_the_member() => _implementation.ShouldContain("Withheld = source.Withheld");
    [Fact] void should_not_map_other_properties() => _implementation.ShouldNotContain("Undeclared");
}

// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries.ModelBound;

namespace TestAssembly.ContractMembers;

[ReadModel]
public record ReadModelWithContractMember(string Name)
{
    [Cratis.Chronicle.Grpc.ContractMember]
    public bool Withheld { get; init; }

    public string Undeclared => Name;

    public static IEnumerable<ReadModelWithContractMember> ForStore(string eventStore) => [];
}

// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Projections;

namespace Cratis.Chronicle.ProjectionEditor.for_ProjectionWithDeclaration;

public class when_getting_a_projection_without_a_declaration : Specification
{
    IProjections _projections;
    ProjectionWithDeclaration _result;

    void Establish()
    {
        _projections = Substitute.For<IProjections>();
        _projections.GetAllDeclarations(Arg.Any<GetAllDeclarationsRequest>()).Returns(
        [
            new Contracts.Projections.ProjectionWithDeclaration { Identifier = "orders", ContainerName = "orders", DeclarationUnavailableReason = "not expressible" }
        ]);
    }

    async Task Because() => _result = (await ProjectionWithDeclaration.AllProjectionsWithDeclarations(_projections, "store")).Single();

    [Fact] void should_tell_why_the_declaration_is_unavailable() => _result.DeclarationUnavailableReason.ShouldEqual("not expressible");
}

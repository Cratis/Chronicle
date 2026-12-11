// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Kernel.Integration.Branches.for_Branches.when_reading_personal_data;

/// <summary>
/// Projects the name of a member.
/// </summary>
public class MemberProjection : IProjectionFor<Member>
{
    /// <inheritdoc/>
    public void Define(IProjectionBuilderFor<Member> builder) => builder
        .From<MemberNamed>(from => from.Set(model => model.Name).To(@event => @event.Name));
}

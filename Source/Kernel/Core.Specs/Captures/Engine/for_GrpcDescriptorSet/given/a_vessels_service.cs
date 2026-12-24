// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_GrpcDescriptorSet.given;

/// <summary>
/// A 'spectrum.Resolver' service with a 'FindVessels' method that takes 'google.protobuf.Empty', as descriptor sets.
/// </summary>
public class a_vessels_service : Specification
{
    protected byte[] _descriptorSet;
    protected byte[] _descriptorSetWithoutImports;

    void Establish()
    {
        _descriptorSet = GrpcDescriptorSets.Vessels(includeWellKnownTypes: true);
        _descriptorSetWithoutImports = GrpcDescriptorSets.Vessels(includeWellKnownTypes: false);
    }
}

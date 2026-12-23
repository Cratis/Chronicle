// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.ExternalServices;

/// <summary>
/// Represents where the kernel gets the description of a gRPC external service's messages from.
/// </summary>
public enum GrpcSchemaSource
{
    /// <summary>
    /// Ask the server through gRPC server reflection. This is the default.
    /// </summary>
    Reflection = 0,

    /// <summary>
    /// Use the protobuf descriptor set the client supplied.
    /// </summary>
    Descriptor = 1
}

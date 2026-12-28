// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.ExternalServices;

/// <summary>
/// Represents where the kernel gets the description of a gRPC external service's messages from.
/// </summary>
public enum GrpcSchemaSource
{
    /// <summary>
    /// Ask the server through gRPC server reflection. This is the default, and what a definition without a schema means.
    /// </summary>
    Reflection = 0,

    /// <summary>
    /// Use the protobuf descriptor set the client supplied. The server is never asked, so it does not need reflection.
    /// </summary>
    Descriptor = 1
}

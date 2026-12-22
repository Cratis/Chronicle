// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Grpc;

/// <summary>
/// Attribute used to include a read model property that is not a constructor parameter in its generated gRPC message.
/// </summary>
/// <remarks>
/// A read model's message is generated from its constructor parameters. Adding a parameter to a released record breaks
/// its constructor and deconstruction, so a member added later can be declared as a property with this attribute instead.
/// </remarks>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ContractMemberAttribute : Attribute;

// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.ModelBound;

/// <summary>
/// Sets IsRewindable to <see langword="false"/> on the model-bound projection definition.
/// </summary>
/// <remarks>
/// The flag is separate from observer replayability; it does not prevent the projection from being replayed.
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false)]
public sealed class NotRewindableAttribute : Attribute, IProjectionAnnotation;

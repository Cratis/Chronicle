// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines;

/// <summary>Indicates that a pipeline acquisition lost to a newer registration or binding.</summary>
internal sealed class ProjectionPipelineAcquisitionSuperseded()
    : InvalidOperationException("Projection pipeline acquisition was superseded.");

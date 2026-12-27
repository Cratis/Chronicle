// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries.ModelBound;

namespace Cratis.Chronicle.Setup.for_KernelCommandExtensionPoints.given;

[ReadModel]
public record ApplicationReadModel(string Value)
{
    public static ApplicationReadModel GetValue() => new("application");
}

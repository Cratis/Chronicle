// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

namespace Cratis.Chronicle.Projections.Kernel.for_KernelProjectionDeclarations.given;

[KernelProjection("ignored-count")]
public class an_ignored_count : IKernelProjectionFor<an_ignored_count.ReadModel>
{
    public void Define(IKernelProjectionBuilder<ReadModel> builder) => builder.FromEvery(from => from.Count(_ => _.Count));

    public class ReadModel
    {
        public string Name { get; set; } = string.Empty;

        [JsonIgnore]
        public int Count { get; set; }
    }
}

// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.CodeAnalysis.Specs.Analyzers.for_GrpcOperationIdempotencyAnalyzer;

public class given_a_builder : Specification
{
    protected static string CreateSource(string usage)
    {
        return string.Join(Environment.NewLine,
        [
            "namespace Cratis.Chronicle.ExternalServices",
            "{",
            "    public enum ExternalServiceIdempotency { Idempotent = 1, NotIdempotent = 2 }",
            "",
            "    public interface IExternalServiceBuilder",
            "    {",
            "        IExternalServiceBuilder GrpcUpsert(string name, string method, string keyField, string bodyField = \"\");",
            "        IExternalServiceBuilder GrpcUpsert(string name, string method, string keyField, ExternalServiceIdempotency idempotency, string bodyField = \"\");",
            "        IExternalServiceBuilder GrpcRemove(string name, string method, string keyField);",
            "        IExternalServiceBuilder GrpcRemove(string name, string method, string keyField, ExternalServiceIdempotency idempotency);",
            "    }",
            "}",
            "",
            "namespace Sample",
            "{",
            "    using Cratis.Chronicle.ExternalServices;",
            "    public class Setup",
            "    {",
            "        public void Configure(IExternalServiceBuilder builder)",
            "        {",
            usage,
            "        }",
            "    }",
            "}"
        ]);
    }
}

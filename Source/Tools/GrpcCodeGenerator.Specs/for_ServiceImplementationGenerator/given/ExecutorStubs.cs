// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Tools.GrpcCodeGenerator.for_ServiceImplementationGenerator.given;

/// <summary>
/// The surface a generated implementation calls into, as source the specs compile alongside it.
/// </summary>
/// <remarks>
/// The real executors are internal to the kernel, and pulling the kernel in here to reach them would make the
/// generator's specs depend on the thing the generator generates for. What these specs are actually checking is
/// that the two generators agree - that the class the implementation generator writes satisfies the interface
/// the interface generator writes, signature for signature. That the implementation also compiles against the
/// real executors is checked on every kernel build, which is where it belongs.
/// </remarks>
public static class ExecutorStubs
{
    /// <summary>
    /// Gets the source declaring the executors and log messages a generated implementation refers to.
    /// </summary>
    public const string Source = """
        namespace Cratis.Chronicle.Services;

        using Cratis.Chronicle.Contracts.Commands;
        using Cratis.Chronicle.Contracts.Queries;
        using Microsoft.Extensions.Logging;

        internal static class CommandExecutor
        {
            internal static async Task<CommandResult> Execute(Cratis.Arc.Commands.ICommandPipeline pipeline, object command)
            {
                await pipeline.Execute(command);
                return new CommandResult();
            }

            internal static Task<CommandResult<TResponse>> Execute<TDomainResponse, TResponse>(Cratis.Arc.Commands.ICommandPipeline pipeline, object command, Func<TDomainResponse, TResponse> mapResponse) =>
                throw new NotSupportedException();
        }

        internal static class QueryExecutor
        {
            internal static IObservable<TData> Canonicalize<TData>(Func<Task<IObservable<TData>>> query, System.Threading.CancellationToken cancellationToken) =>
                throw new NotSupportedException();

            internal static IObservable<QueryResult<TData>> Execute<TData>(Func<IObservable<TData>> query, Action<Exception, Guid>? onError = null) =>
                throw new NotSupportedException();

            internal static Task<QueryResult<TData>> Execute<TData>(Func<Task<TData>> query, Action<Exception, Guid>? onError = null) =>
                throw new NotSupportedException();

            internal static IObservable<QueryResult<TData>> Execute<TData>(ProtoBuf.Grpc.CallContext callContext, QueryRouting routing, Func<IObservable<TData>> query, Action<Exception, Guid>? onError = null) =>
                throw new NotSupportedException();

            internal static Task<QueryResult<TData>> Execute<TData>(ProtoBuf.Grpc.CallContext callContext, QueryRouting routing, Func<Task<TData>> query, Action<Exception, Guid>? onError = null) =>
                throw new NotSupportedException();
        }

        internal readonly record struct QueryRouting(string? Store, string? Namespace = null, string? First = null, string? Second = null, string? Third = null, string? Fourth = null, string? Fifth = null, string? Capability = null, bool ApplicationScope = false);

        internal static class ServiceLogMessages
        {
            internal static void QueryFailed(this ILogger logger, Exception exception, string service, string query, Guid correlationId)
            {
            }
        }
        """;
}

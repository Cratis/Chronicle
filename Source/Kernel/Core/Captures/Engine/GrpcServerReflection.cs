// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Google.Protobuf;
using Google.Protobuf.Reflection;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;

namespace Cratis.Chronicle.Captures.Engine;

/// <summary>
/// Finds the descriptor of a gRPC method by asking the server's reflection service, so a capture can call and read a service
/// it has no generated types for. The v1 reflection service is asked first, and the v1alpha one the older servers carry after it.
/// </summary>
public static class GrpcServerReflection
{
    static readonly Dictionary<string, FileDescriptor> _wellKnown = new[]
    {
        AnyReflection.Descriptor,
        ApiReflection.Descriptor,
        DescriptorReflection.Descriptor,
        DurationReflection.Descriptor,
        EmptyReflection.Descriptor,
        FieldMaskReflection.Descriptor,
        SourceContextReflection.Descriptor,
        StructReflection.Descriptor,
        TimestampReflection.Descriptor,
        TypeReflection.Descriptor,
        WrappersReflection.Descriptor
    }.ToDictionary(_ => _.Name);

    /// <summary>
    /// Defines a reflection session with a server, in one version of the reflection protocol.
    /// </summary>
    interface IReflectionSession
    {
        /// <summary>
        /// Gets the serialized files that contain a symbol, and so describe it.
        /// </summary>
        /// <param name="symbol">The fully qualified name of the symbol.</param>
        /// <returns>The serialized file descriptors.</returns>
        Task<IReadOnlyList<ByteString>> FileContainingSymbol(string symbol);

        /// <summary>
        /// Gets the serialized file of a name, for a dependency of another file.
        /// </summary>
        /// <param name="filename">The name of the file.</param>
        /// <returns>The serialized file descriptors.</returns>
        Task<IReadOnlyList<ByteString>> FileByFilename(string filename);
    }

    /// <summary>
    /// Gets the descriptors of the protobuf well-known types the kernel carries, by file name.
    /// </summary>
    internal static IReadOnlyDictionary<string, FileDescriptor> WellKnown => _wellKnown;

    /// <summary>
    /// Find the <see cref="MethodDescriptor"/> of a method on a server.
    /// </summary>
    /// <param name="invoker">The <see cref="CallInvoker"/> to reach the server with.</param>
    /// <param name="route">The <see cref="GrpcCaptureRoute"/> naming the service and method.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The <see cref="MethodDescriptor"/>.</returns>
    /// <exception cref="InvalidOperationException">The server has no reflection, or no such service or method.</exception>
    public static async Task<MethodDescriptor> FindMethod(CallInvoker invoker, GrpcCaptureRoute route, CancellationToken cancellationToken)
    {
        IReflectionSession session = new V1Session(invoker, cancellationToken);
        IReadOnlyList<ByteString> files;
        try
        {
            files = await session.FileContainingSymbol(route.Service);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.Unimplemented)
        {
            session = new V1AlphaSession(invoker, cancellationToken);
            files = await session.FileContainingSymbol(route.Service);
        }

        var protos = new Dictionary<string, FileEntry>();
        foreach (var file in files)
        {
            var entry = FileEntry.From(file);
            protos[entry.Name] = entry;
        }

        await FetchMissingDependencies(session, protos);

        var ordered = new List<ByteString>();
        var added = new HashSet<string>();
        foreach (var name in protos.Keys.ToArray())
        {
            Order(name, protos, added, ordered);
        }

        var descriptors = FileDescriptor.BuildFromByteStrings(ordered);
        var service = descriptors.SelectMany(_ => _.Services).FirstOrDefault(_ => _.FullName == route.Service)
            ?? throw new InvalidOperationException($"The server does not describe a service named '{route.Service}'.");
        return service.FindMethodByName(route.Method)
            ?? throw new InvalidOperationException($"The service '{route.Service}' has no method named '{route.Method}'.");
    }

    static async Task FetchMissingDependencies(IReflectionSession session, Dictionary<string, FileEntry> protos)
    {
        var pending = true;
        while (pending)
        {
            pending = false;
            foreach (var dependency in protos.Values.SelectMany(_ => _.Dependencies).Distinct().Where(_ => !protos.ContainsKey(_)).ToArray())
            {
                if (_wellKnown.TryGetValue(dependency, out var wellKnown))
                {
                    protos[dependency] = FileEntry.From(wellKnown.SerializedData);
                    pending = true;
                    continue;
                }

                foreach (var file in await session.FileByFilename(dependency))
                {
                    var entry = FileEntry.From(file);
                    protos.TryAdd(entry.Name, entry);
                }

                pending = true;
            }
        }
    }

    static void Order(string name, Dictionary<string, FileEntry> protos, HashSet<string> added, List<ByteString> ordered)
    {
        if (!added.Add(name))
        {
            return;
        }

        foreach (var dependency in protos[name].Dependencies)
        {
            Order(dependency, protos, added, ordered);
        }

        ordered.Add(protos[name].Bytes);
    }

    /// <summary>
    /// Represents a serialized file descriptor, with the name it has and the files it imports.
    /// </summary>
    /// <param name="Name">The name of the file.</param>
    /// <param name="Dependencies">The names of the files it imports.</param>
    /// <param name="Bytes">The serialized descriptor.</param>
    internal sealed record FileEntry(string Name, IReadOnlyList<string> Dependencies, ByteString Bytes)
    {
        /// <summary>
        /// Reads the name and the imports of a serialized file descriptor: field 1 is the name and field 3 each file it imports.
        /// </summary>
        /// <param name="bytes">The serialized file descriptor.</param>
        /// <returns>The <see cref="FileEntry"/>.</returns>
        public static FileEntry From(ByteString bytes)
        {
            var name = string.Empty;
            var dependencies = new List<string>();
            var input = bytes.CreateCodedInput();
            uint tag;
            while ((tag = input.ReadTag()) != 0)
            {
                switch (WireFormat.GetTagFieldNumber(tag))
                {
                    case 1:
                        name = input.ReadString();
                        break;
                    case 3:
                        dependencies.Add(input.ReadString());
                        break;
                    default:
                        input.SkipLastField();
                        break;
                }
            }

            return new(name, dependencies, bytes);
        }
    }

    sealed class V1Session(CallInvoker invoker, CancellationToken cancellationToken) : IReflectionSession
    {
        readonly global::Grpc.Reflection.V1.ServerReflection.ServerReflectionClient _client = new(invoker);

        public Task<IReadOnlyList<ByteString>> FileContainingSymbol(string symbol) =>
            Ask(new global::Grpc.Reflection.V1.ServerReflectionRequest { FileContainingSymbol = symbol });

        public Task<IReadOnlyList<ByteString>> FileByFilename(string filename) =>
            Ask(new global::Grpc.Reflection.V1.ServerReflectionRequest { FileByFilename = filename });

        async Task<IReadOnlyList<ByteString>> Ask(global::Grpc.Reflection.V1.ServerReflectionRequest request)
        {
            using var call = _client.ServerReflectionInfo(cancellationToken: cancellationToken);
            await call.RequestStream.WriteAsync(request, cancellationToken);
            await call.RequestStream.CompleteAsync();
            if (!await call.ResponseStream.MoveNext(cancellationToken))
            {
                throw new InvalidOperationException("The server's reflection service gave no answer.");
            }

            var response = call.ResponseStream.Current;
            if (response.MessageResponseCase == global::Grpc.Reflection.V1.ServerReflectionResponse.MessageResponseOneofCase.ErrorResponse)
            {
                throw new InvalidOperationException($"The server's reflection service says: {response.ErrorResponse.ErrorMessage}");
            }

            return [.. response.FileDescriptorResponse.FileDescriptorProto];
        }
    }

    sealed class V1AlphaSession(CallInvoker invoker, CancellationToken cancellationToken) : IReflectionSession
    {
        readonly global::Grpc.Reflection.V1Alpha.ServerReflection.ServerReflectionClient _client = new(invoker);

        public Task<IReadOnlyList<ByteString>> FileContainingSymbol(string symbol) =>
            Ask(new global::Grpc.Reflection.V1Alpha.ServerReflectionRequest { FileContainingSymbol = symbol });

        public Task<IReadOnlyList<ByteString>> FileByFilename(string filename) =>
            Ask(new global::Grpc.Reflection.V1Alpha.ServerReflectionRequest { FileByFilename = filename });

        async Task<IReadOnlyList<ByteString>> Ask(global::Grpc.Reflection.V1Alpha.ServerReflectionRequest request)
        {
            using var call = _client.ServerReflectionInfo(cancellationToken: cancellationToken);
            await call.RequestStream.WriteAsync(request, cancellationToken);
            await call.RequestStream.CompleteAsync();
            if (!await call.ResponseStream.MoveNext(cancellationToken))
            {
                throw new InvalidOperationException("The server's reflection service gave no answer.");
            }

            var response = call.ResponseStream.Current;
            if (response.MessageResponseCase == global::Grpc.Reflection.V1Alpha.ServerReflectionResponse.MessageResponseOneofCase.ErrorResponse)
            {
                throw new InvalidOperationException($"The server's reflection service says: {response.ErrorResponse.ErrorMessage}");
            }

            return [.. response.FileDescriptorResponse.FileDescriptorProto];
        }
    }
}

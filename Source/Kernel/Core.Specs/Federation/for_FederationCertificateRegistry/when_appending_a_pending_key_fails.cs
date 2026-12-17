// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Federation.for_FederationCertificateRegistry;

[PerFactSpecificationLifecycle]
public class when_appending_a_pending_key_fails : given.a_federation_registry
{
    [Fact]
    async Task should_fail_with_no_key_material_when_the_append_is_refused()
    {
        var staged = new FederationPendingKeyStaged("enrollment", DateTimeOffset.UtcNow, "staging", "simulated-wrapped-value");
        _pendingAppend = (_, _) => AppendResult.Failed(CorrelationId.New(), new AppendError[] { $"{nameof(staged.ProtectedPrivateKey)}: {staged.ProtectedPrivateKey}" });
        using var registry = CreateCertificateRegistry();

        var failure = await Catch.Exception(() => registry.Append("pending-identity", staged));

        failure.ShouldBeOfExactType<FederationEventAppendFailed>();
        failure.Message.Contains(nameof(staged.ProtectedPrivateKey), StringComparison.Ordinal).ShouldBeFalse();
        failure.Message.Contains(staged.ProtectedPrivateKey, StringComparison.Ordinal).ShouldBeFalse();
        (await registry.GetPendingKey()).ShouldBeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_report_an_append_exception_without_its_message_or_inner_exception(bool installing)
    {
        const string wrappedKey = "simulated-wrapped-value";
        var staged = new FederationPendingKeyStaged("enrollment", DateTimeOffset.UtcNow, "staging", wrappedKey);
        var installed = new FederationIdentityInstalled("subject", "serial", default, default, "endpoint", "fingerprint", "authority", "certificate", wrappedKey, "enrollment", staged.StagingId);
        var originalFailure = new InvalidOperationException($"Cannot append {wrappedKey}");
        _pendingAppend = (_, _) => throw originalFailure;
        _objectAppend = _ => throw originalFailure;
        if (installing)
        {
            Seed("pending-identity", staged);
        }

        using var registry = CreateCertificateRegistry();

        var failure = await Catch.Exception(() => installing
            ? registry.Append("identity", installed)
            : registry.Append("pending-identity", staged));

        failure.ShouldBeOfExactType<FederationEventAppendFailed>();
        failure.Message.Contains(wrappedKey, StringComparison.Ordinal).ShouldBeFalse();
        failure.InnerException.ShouldBeNull();
        (await registry.GetPendingKey()).ShouldEqual(installing ? staged : null);
    }
}

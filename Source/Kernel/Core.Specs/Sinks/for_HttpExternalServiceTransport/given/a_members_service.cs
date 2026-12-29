// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.ExternalServices;

namespace Cratis.Chronicle.Sinks.for_HttpExternalServiceTransport.given;

/// <summary>
/// An HTTP service whose members are addressed by a group and a member, that records what it is called with.
/// </summary>
public class a_members_service : Specification
{
    protected HttpRequestMessage _request;
    protected string _body;
    protected HttpStatusCode _status = HttpStatusCode.OK;
    protected string _response = string.Empty;
    protected HttpExternalServiceTransport _transport;
    protected ExternalServiceCall _call = new("crm", "idem-1", "corr-1");
    protected ExternalServiceKey _key = ExternalServiceKey.From(new(CompositeKeyOf("staff", "ada"), Cratis.Chronicle.Properties.ArrayIndexers.NoIndexers));

    protected virtual IReadOnlyDictionary<string, ExternalServiceOperation> Operations => new Dictionary<string, ExternalServiceOperation>
    {
        ["PutMember"] = new(
            ExternalServiceOperationRole.Upsert,
            "PUT",
            "/groups/{group}/members/{member}",
            BodyMap: new Dictionary<string, string> { ["display_name"] = "DisplayName" },
            BodyOmit: ["Id"],
            BodyValues: new Dictionary<string, string> { ["source"] = "chronicle" }),
        ["PatchMember"] = new(
            ExternalServiceOperationRole.Upsert,
            "PATCH",
            "/groups/{group}/members/{member}",
            Body: ExternalServiceOperationBody.Patch,
            BodyMap: new Dictionary<string, string> { ["display_name"] = "DisplayName" },
            BodyOmit: ["Id"]),
        ["MergeMember"] = new(
            ExternalServiceOperationRole.Upsert,
            "PATCH",
            "/groups/{group}/members/{member}",
            Body: ExternalServiceOperationBody.MergePatch,
            BodyMap: new Dictionary<string, string> { ["display_name"] = "DisplayName" }),
        ["PutSecretMember"] = new(
            ExternalServiceOperationRole.Upsert,
            "PUT",
            "/groups/{group}/members/{member}",
            BodyValues: new Dictionary<string, string> { ["password"] = "{env:CHRONICLE_SPEC_MEMBER_SECRET}" }),
        ["ListMembers"] = new(
            ExternalServiceOperationRole.Read,
            "GET",
            "/groups/{group}/members",
            ResponsePath: "items",
            ResponseMatch: new Dictionary<string, string> { ["id"] = "{member}" }),
        ["DeleteMember"] = new(ExternalServiceOperationRole.Remove, "DELETE", "/groups/{group}/members/{member}?force=true&who={member}")
    };

    protected static object CompositeKeyOf(string group, string member)
    {
        var parts = new System.Dynamic.ExpandoObject();
        ((IDictionary<string, object?>)parts)["group"] = group;
        ((IDictionary<string, object?>)parts)["member"] = member;
        return parts;
    }

    void Establish()
    {
        var factory = Substitute.For<IExternalServiceHttpClientFactory>();
        factory.Create(Arg.Any<ExternalServiceDefinition>()).Returns(_ => Task.FromResult(new HttpClient(new members_handler(this)) { BaseAddress = new Uri("https://members.example/api/") }));
        var service = new ExternalServiceDefinition(
            "members",
            "MembersApi",
            new(
                ExternalServiceEndpointType.Http,
                new("https://members.example/api", ExternalServiceAuthorization.None, new Dictionary<string, string>()),
                Writes: new(true, Operations)));
        _transport = new(service, factory);
    }

    sealed class members_handler(a_members_service owner) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            owner._request = request;
            owner._body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(owner._status) { Content = new StringContent(owner._response) };
        }
    }
}

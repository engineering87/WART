// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE for details)
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using WART_Core.Configuration;
using WART_Core.Enum;
using WART_Core.Middleware;

#pragma warning disable CS0618 // HubType.NoAuthentication and the no-auth overloads are obsolete but still supported

namespace WART_Tests.EndToEnd
{
    /// <summary>
    /// End-to-end tests: real API calls on an in-memory server, events received by real SignalR clients.
    /// </summary>
    public class WartEndToEndTests
    {
        private static readonly TimeSpan Silence = TimeSpan.FromSeconds(2);

        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement;

        [Fact]
        public async Task NoAuth_Controller_Call_Is_Broadcast_With_Request_And_Response()
        {
            await using var host = await WartTestHost.StartAsync(HubType.NoAuthentication);
            var events = await host.ConnectAsync();

            var response = await host.CreateClient().GetAsync("/e2e/noauth/ping/42?tag=hello", Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var evt = Parse(await events.NextAsync());
            Assert.Equal("GET", evt.GetProperty("HttpMethod").GetString());
            Assert.Equal("/e2e/noauth/ping/42", evt.GetProperty("HttpPath").GetString());
            var request = evt.GetProperty("JsonRequestPayload");
            Assert.Equal(42, request.GetProperty("id").GetInt32());
            Assert.Equal("hello", request.GetProperty("tag").GetString());
            Assert.Equal(42, evt.GetProperty("JsonResponsePayload").GetProperty("id").GetInt32());
        }

        [Fact]
        public async Task Excluded_Controller_Action_Is_Not_Broadcast()
        {
            await using var host = await WartTestHost.StartAsync(HubType.NoAuthentication);
            var events = await host.ConnectAsync();
            var client = host.CreateClient();

            await client.GetAsync("/e2e/noauth/excluded", Ct);
            await client.GetAsync("/e2e/noauth/ping/1", Ct);

            // The first event received is the one of the non-excluded call.
            var evt = Parse(await events.NextAsync());
            Assert.Equal("/e2e/noauth/ping/1", evt.GetProperty("HttpPath").GetString());
            Assert.False(await events.ReceivesAnyAsync(Silence));
        }

        [Fact]
        public async Task NoAuth_Hub_Denies_Group_Subscription()
        {
            await using var host = await WartTestHost.StartAsync(HubType.NoAuthentication);
            var events = await host.ConnectAsync(group: "team");

            var client = host.CreateClient();
            await client.GetAsync("/e2e/noauth/group", Ct);
            await client.GetAsync("/e2e/noauth/ping/2", Ct);

            // Anonymous connections cannot join groups: the group event never reaches them,
            // while broadcast events still do.
            var evt = Parse(await events.NextAsync());
            Assert.Equal("/e2e/noauth/ping/2", evt.GetProperty("HttpPath").GetString());
            Assert.False(await events.ReceivesAnyAsync(Silence));
        }

        [Fact]
        public async Task MinimalApi_Endpoints_Are_Broadcast_Excluded_And_Grouped()
        {
            await using var host = await WartTestHost.StartAsync(HubType.JwtAuthentication);
            var token = WartTestHost.CreateJwt();
            var everyone = await host.ConnectAsync(accessToken: token);
            var team = await host.ConnectAsync(accessToken: token, group: "team");
            var client = host.CreateClient();

            await client.GetAsync("/min/excluded", Ct);
            await client.GetAsync("/min/group", Ct);

            // Only the group member receives the group event; the excluded call produces nothing.
            var groupEvent = Parse(await team.NextAsync());
            Assert.Equal("/min/group", groupEvent.GetProperty("HttpPath").GetString());

            await client.GetAsync("/min/ping", Ct);
            var pingForEveryone = Parse(await everyone.NextAsync());
            Assert.Equal("/min/ping", pingForEveryone.GetProperty("HttpPath").GetString());
            // IResult handlers: the response payload is the serialized result object (value and status code).
            var result = pingForEveryone.GetProperty("JsonResponsePayload");
            Assert.True(result.GetProperty("Value").GetProperty("pong").GetBoolean());
            Assert.Equal(200, result.GetProperty("StatusCode").GetInt32());

            var pingForTeam = Parse(await team.NextAsync());
            Assert.Equal("/min/ping", pingForTeam.GetProperty("HttpPath").GetString());
        }

        [Fact]
        public async Task Jwt_Controller_Post_Is_Broadcast_With_Body_And_Group_Is_Delivered_Once()
        {
            await using var host = await WartTestHost.StartAsync(HubType.JwtAuthentication);
            var token = WartTestHost.CreateJwt();
            var team = await host.ConnectAsync(accessToken: token, group: "team");
            var client = host.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var created = await client.PostAsJsonAsync("/e2e/jwt/items", new E2eItem(7, "seven"), Ct);
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);

            var evt = Parse(await team.NextAsync());
            Assert.Equal("POST", evt.GetProperty("HttpMethod").GetString());
            // Arguments are keyed by parameter name; property names keep the C# casing.
            Assert.Equal("seven", evt.GetProperty("JsonRequestPayload").GetProperty("item").GetProperty("Name").GetString());
            Assert.Equal(7, evt.GetProperty("JsonResponsePayload").GetProperty("Id").GetInt32());

            // [GroupWart("team", " team ", "")] normalizes to a single group: one delivery only.
            await client.GetAsync("/e2e/jwt/group", Ct);
            var groupEvent = Parse(await team.NextAsync());
            Assert.Equal("/e2e/jwt/group", groupEvent.GetProperty("HttpPath").GetString());
            Assert.False(await team.ReceivesAnyAsync(Silence));
        }

        [Fact]
        public async Task Jwt_Hub_Rejects_Connections_Without_Token()
        {
            await using var host = await WartTestHost.StartAsync(HubType.JwtAuthentication);

            await Assert.ThrowsAnyAsync<HttpRequestException>(() => host.ConnectAsync());
        }

        [Fact]
        public async Task Cookie_Hub_Requires_Sign_In_And_Broadcasts_Events()
        {
            await using var host = await WartTestHost.StartAsync(HubType.CookieAuthentication);

            var negotiate = await host.CreateClient().PostAsync("/warthub/negotiate?negotiateVersion=1", null, Ct);
            Assert.NotEqual(HttpStatusCode.OK, negotiate.StatusCode);

            var cookie = await host.LoginWithCookieAsync();
            var events = await host.ConnectAsync(cookie: cookie, group: "team");

            var request = new HttpRequestMessage(HttpMethod.Get, "/e2e/cookie/ping");
            request.Headers.Add("Cookie", cookie);
            Assert.Equal(HttpStatusCode.OK, (await host.CreateClient().SendAsync(request, Ct)).StatusCode);

            var evt = Parse(await events.NextAsync());
            Assert.Equal("/e2e/cookie/ping", evt.GetProperty("HttpPath").GetString());
        }

        [Theory]
        [InlineData(HubType.NoAuthentication)]
        [InlineData(HubType.JwtAuthentication)]
        [InlineData(HubType.CookieAuthentication)]
        public async Task Custom_Hub_Names_Are_Mapped_For_Every_Hub_Type(HubType hubType)
        {
            await using var host = await WartTestHost.StartAsync(hubType,
                app => app.UseWartMiddleware(["hub-a", "/hub-b/", " ", "hub-a"], hubType));
            var client = host.CreateClient();
            if (hubType == HubType.JwtAuthentication)
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", WartTestHost.CreateJwt());
            if (hubType == HubType.CookieAuthentication)
                client.DefaultRequestHeaders.Add("Cookie", await host.LoginWithCookieAsync());

            foreach (var hub in new[] { "/hub-a", "/hub-b" })
            {
                var response = await client.PostAsync(hub + "/negotiate?negotiateVersion=1", null, Ct);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            }

            var unmapped = await client.PostAsync("/warthub/negotiate?negotiateVersion=1", null, Ct);
            Assert.Equal(HttpStatusCode.NotFound, unmapped.StatusCode);
        }

        [Theory]
        [InlineData(HubType.NoAuthentication)]
        [InlineData(HubType.JwtAuthentication)]
        [InlineData(HubType.CookieAuthentication)]
        public async Task Single_Custom_Hub_Name_Is_Mapped_For_Every_Hub_Type(HubType hubType)
        {
            await using var host = await WartTestHost.StartAsync(hubType,
                app => app.UseWartMiddleware("/custom/", hubType));
            var token = hubType == HubType.JwtAuthentication ? WartTestHost.CreateJwt() : null;
            var cookie = hubType == HubType.CookieAuthentication ? await host.LoginWithCookieAsync() : null;

            var events = await host.ConnectAsync("/custom", accessToken: token, cookie: cookie);
            var request = new HttpRequestMessage(HttpMethod.Get, "/min/ping");
            await host.CreateClient().SendAsync(request, Ct);

            Assert.Equal("/min/ping", Parse(await events.NextAsync()).GetProperty("HttpPath").GetString());
        }

        [Fact]
        public async Task Obsolete_NoAuth_Overloads_Map_The_Hubs()
        {
            await using (var host = await WartTestHost.StartAsync(HubType.NoAuthentication, app => app.UseWartMiddleware()))
            {
                var events = await host.ConnectAsync();
                await host.CreateClient().GetAsync("/min/ping", Ct);
                Assert.NotNull(await events.NextAsync());
            }

            await using (var host = await WartTestHost.StartAsync(HubType.NoAuthentication, app => app.UseWartMiddleware("named")))
            {
                var response = await host.CreateClient().PostAsync("/named/negotiate?negotiateVersion=1", null, Ct);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            }

            await using (var host = await WartTestHost.StartAsync(HubType.NoAuthentication,
                app => app.UseWartMiddleware(new[] { "one", "two" })))
            {
                var client = host.CreateClient();
                Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/one/negotiate?negotiateVersion=1", null, Ct)).StatusCode);
                Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/two/negotiate?negotiateVersion=1", null, Ct)).StatusCode);
            }
        }

        [Fact]
        public async Task Invalid_Hub_Names_Are_Rejected()
        {
            await Assert.ThrowsAsync<ArgumentException>(() =>
                WartTestHost.StartAsync(HubType.NoAuthentication, app => app.UseWartMiddleware(" ")));
            await Assert.ThrowsAsync<ArgumentException>(() =>
                WartTestHost.StartAsync(HubType.JwtAuthentication, app => app.UseWartMiddleware("", HubType.JwtAuthentication)));
            await Assert.ThrowsAsync<ArgumentNullException>(() =>
                WartTestHost.StartAsync(HubType.NoAuthentication, app => app.UseWartMiddleware((IEnumerable<string>)null!)));
            await Assert.ThrowsAsync<ArgumentNullException>(() =>
                WartTestHost.StartAsync(HubType.JwtAuthentication, app => app.UseWartMiddleware((IEnumerable<string>)null!, HubType.JwtAuthentication)));
        }

        [Fact]
        public async Task Sensitive_Values_Are_Redacted_In_Controller_Events()
        {
            await using var host = await WartTestHost.StartAsync(HubType.JwtAuthentication);
            var token = WartTestHost.CreateJwt();
            var events = await host.ConnectAsync(accessToken: token);
            var client = host.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await client.PostAsJsonAsync("/e2e/jwt/login", new E2eLogin("mario", "P@ssw0rd!"), Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            // The API response itself is not changed: only the event is redacted.
            Assert.Contains("issued-token", await response.Content.ReadAsStringAsync(Ct));

            var json = await events.NextAsync();
            Assert.DoesNotContain("P@ssw0rd!", json);
            Assert.DoesNotContain("issued-token", json);

            var evt = Parse(json);
            var login = evt.GetProperty("JsonRequestPayload").GetProperty("login");
            Assert.Equal("mario", login.GetProperty("UserName").GetString());
            Assert.Equal(WartOptions.RedactedValue, login.GetProperty("Password").GetString());
            var result = evt.GetProperty("JsonResponsePayload");
            Assert.Equal(WartOptions.RedactedValue, result.GetProperty("AccessToken").GetString());
            Assert.Equal(3600, result.GetProperty("ExpiresIn").GetInt32());
        }

        [Fact]
        public async Task WartSensitive_Properties_Are_Redacted_In_Minimal_Api_Events()
        {
            await using var host = await WartTestHost.StartAsync(HubType.JwtAuthentication);
            var events = await host.ConnectAsync(accessToken: WartTestHost.CreateJwt());

            await host.CreateClient().PostAsJsonAsync("/min/customers", new E2eCustomer("Mario", "RSSMRA80A01H501U"), Ct);

            var json = await events.NextAsync();
            Assert.DoesNotContain("RSSMRA80A01H501U", json);
            var evt = Parse(json);
            Assert.Equal("***", evt.GetProperty("JsonRequestPayload").GetProperty("customer").GetProperty("TaxCode").GetString());
            Assert.Equal("Mario", evt.GetProperty("JsonResponsePayload").GetProperty("Value").GetProperty("Name").GetString());
            Assert.Equal("***", evt.GetProperty("JsonResponsePayload").GetProperty("Value").GetProperty("TaxCode").GetString());
        }

        [Fact]
        public async Task Redaction_Can_Be_Configured_With_WartOptions()
        {
            await using var host = await WartTestHost.StartAsync(HubType.JwtAuthentication,
                configureServices: services => services.Configure<WartOptions>(o =>
                {
                    o.SensitiveKeywords.Add("username");
                    o.SensitiveKeywords.Remove("password");
                }));
            var token = WartTestHost.CreateJwt();
            var events = await host.ConnectAsync(accessToken: token);
            var client = host.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            await client.PostAsJsonAsync("/e2e/jwt/login", new E2eLogin("mario", "visible"), Ct);

            var login = Parse(await events.NextAsync()).GetProperty("JsonRequestPayload").GetProperty("login");
            Assert.Equal("***", login.GetProperty("UserName").GetString());
            Assert.Equal("visible", login.GetProperty("Password").GetString());
        }

        [Fact]
        public async Task Events_Carry_The_Http_Status_Code()
        {
            await using var host = await WartTestHost.StartAsync(HubType.JwtAuthentication);
            var token = WartTestHost.CreateJwt();
            var events = await host.ConnectAsync(accessToken: token);
            var client = host.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            async Task<(string Path, int Status)> CallAsync(Func<Task<HttpResponseMessage>> call)
            {
                var response = await call();
                var evt = Parse(await events.NextAsync());
                Assert.Equal((int)response.StatusCode, evt.GetProperty("HttpStatusCode").GetInt32());
                return (evt.GetProperty("HttpPath").GetString()!, evt.GetProperty("HttpStatusCode").GetInt32());
            }

            // Controllers: Created(...) and Ok(...)
            Assert.Equal(("/e2e/jwt/items", 201), await CallAsync(() => client.PostAsJsonAsync("/e2e/jwt/items", new E2eItem(1, "one"), Ct)));
            // Minimal APIs: IResult and plain values
            Assert.Equal(("/min/created", 201), await CallAsync(() => client.PostAsync("/min/created", null, Ct)));
            Assert.Equal(("/min/ping", 200), await CallAsync(() => client.GetAsync("/min/ping", Ct)));
            Assert.Equal(("/min/plain", 200), await CallAsync(() => client.GetAsync("/min/plain", Ct)));
        }

        [Fact]
        public async Task Error_Responses_With_A_Value_Carry_Their_Status_Code()
        {
            await using var host = await WartTestHost.StartAsync(HubType.NoAuthentication);
            var events = await host.ConnectAsync();

            var response = await host.CreateClient().GetAsync("/e2e/noauth/missing", Ct);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

            Assert.Equal(404, Parse(await events.NextAsync()).GetProperty("HttpStatusCode").GetInt32());
        }

        [Fact]
        public async Task OptIn_Mode_Generates_Events_Only_For_Included_Endpoints()
        {
            await using var host = await WartTestHost.StartAsync(HubType.NoAuthentication,
                configureServices: services => services.Configure<WartOptions>(o => o.EndpointSelection = WartEndpointSelection.OptIn));
            var events = await host.ConnectAsync();
            var client = host.CreateClient();

            // Not included: no events
            await client.GetAsync("/e2e/noauth/ping/1", Ct);
            await client.GetAsync("/min/ping", Ct);
            // Included and excluded: exclusion wins
            await client.GetAsync("/min/included-and-excluded", Ct);
            // Included
            await client.GetAsync("/e2e/noauth/included", Ct);
            await client.GetAsync("/min/included", Ct);

            var first = Parse(await events.NextAsync()).GetProperty("HttpPath").GetString();
            var second = Parse(await events.NextAsync()).GetProperty("HttpPath").GetString();
            Assert.Equal(["/e2e/noauth/included", "/min/included"], new[] { first, second }.Order().ToArray());
            Assert.False(await events.ReceivesAnyAsync(Silence));
        }

        [Fact]
        public async Task IncludeWart_Has_No_Effect_In_Default_Mode()
        {
            await using var host = await WartTestHost.StartAsync(HubType.NoAuthentication);
            var events = await host.ConnectAsync();

            await host.CreateClient().GetAsync("/e2e/noauth/ping/3", Ct);

            Assert.Equal("/e2e/noauth/ping/3", Parse(await events.NextAsync()).GetProperty("HttpPath").GetString());
        }

        [Theory]
        [InlineData(HubType.NoAuthentication)]
        [InlineData(HubType.JwtAuthentication)]
        [InlineData(HubType.CookieAuthentication)]
        public async Task Minimal_Api_Only_Application_Starts_Without_Registering_Controllers(HubType hubType)
        {
            // Regression: UseWartMiddleware used to call MapControllers() unconditionally,
            // which throws at startup when AddControllers() was not called.
            await using var host = await WartTestHost.StartAsync(hubType, addControllers: false);
            var token = hubType == HubType.JwtAuthentication ? WartTestHost.CreateJwt() : null;
            var cookie = hubType == HubType.CookieAuthentication ? await host.LoginWithCookieAsync() : null;
            var events = await host.ConnectAsync(accessToken: token, cookie: cookie);

            await host.CreateClient().GetAsync("/min/ping", Ct);

            Assert.Equal("/min/ping", Parse(await events.NextAsync()).GetProperty("HttpPath").GetString());
        }
    }
}

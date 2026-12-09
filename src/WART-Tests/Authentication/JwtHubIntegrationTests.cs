// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE.txt for details)
using System.Net;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using WART_Api;

namespace WART_Tests.Authentication
{
    public class JwtHubIntegrationTests : IClassFixture<WebApplicationFactory<Startup>>
    {
        // Same key used by the sample WART-Api Startup.
        private const string SampleKey = "dn3341fmcscscwe28419brhwbwgbss4t";

        private readonly WebApplicationFactory<Startup> _factory;

        public JwtHubIntegrationTests(WebApplicationFactory<Startup> factory) => _factory = factory;

        private static string CreateToken(DateTime notBefore, DateTime expires)
        {
            var handler = new JsonWebTokenHandler();
            return handler.CreateToken(new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity([new Claim(ClaimTypes.Name, "tester")]),
                NotBefore = notBefore,
                Expires = expires,
                IssuedAt = notBefore,
                SigningCredentials = new SigningCredentials(
                    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SampleKey)), SecurityAlgorithms.HmacSha256)
            });
        }

        private async Task<HttpStatusCode> NegotiateAsync(string? token)
        {
            var client = _factory.CreateClient();
            var url = "/warthub/negotiate?negotiateVersion=1" + (token is null ? "" : "&access_token=" + token);
            var response = await client.PostAsync(url, null, TestContext.Current.CancellationToken);
            return response.StatusCode;
        }

        [Fact]
        public async Task Hub_Negotiate_With_Query_Token_Succeeds()
        {
            var token = CreateToken(DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(10));

            Assert.Equal(HttpStatusCode.OK, await NegotiateAsync(token));
        }

        [Fact]
        public async Task Hub_Negotiate_Without_Token_Is_Unauthorized()
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await NegotiateAsync(null));
        }

        [Fact]
        public async Task Hub_Negotiate_With_NotYetValid_Token_Is_Unauthorized()
        {
            var token = CreateToken(DateTime.UtcNow.AddMinutes(10), DateTime.UtcNow.AddMinutes(20));

            Assert.Equal(HttpStatusCode.Unauthorized, await NegotiateAsync(token));
        }

        [Fact]
        public async Task Hub_Negotiate_With_Expired_Token_Is_Unauthorized()
        {
            var token = CreateToken(DateTime.UtcNow.AddMinutes(-20), DateTime.UtcNow.AddMinutes(-10));

            Assert.Equal(HttpStatusCode.Unauthorized, await NegotiateAsync(token));
        }
    }
}

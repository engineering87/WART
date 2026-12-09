// (c) 2026 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE for details)
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using WART_Core.Configuration;
using WART_Core.Entity;
using WART_Core.Filters;
using WART_Core.Helpers;

namespace WART_Tests.Helpers
{
    public class PayloadRedactorTests
    {
        private static readonly string[] DefaultKeywords =
            WartOptions.DefaultSensitiveKeywords.Select(PayloadRedactor.Normalize).ToArray();

        private static JsonElement RedactDefault(string json)
            => JsonDocument.Parse(PayloadRedactor.Redact(json, DefaultKeywords)).RootElement;

        [Theory]
        [InlineData("password")]
        [InlineData("Password")]
        [InlineData("newPassword")]
        [InlineData("access_token")]
        [InlineData("RefreshToken")]
        [InlineData("X-Api-Key")]
        [InlineData("api.key")]
        [InlineData("ClientSecret")]
        [InlineData("Authorization")]
        [InlineData("creditCardNumber")]
        [InlineData("IBAN")]
        public void Default_Keywords_Redact_Common_Sensitive_Names(string name)
        {
            var result = RedactDefault($"{{\"{name}\": \"value\", \"Name\": \"visible\"}}");

            Assert.Equal(WartOptions.RedactedValue, result.GetProperty(name).GetString());
            Assert.Equal("visible", result.GetProperty("Name").GetString());
        }

        [Fact]
        public void Nested_Objects_And_Arrays_Are_Redacted()
        {
            var json = """
                {
                  "order": { "Id": 1, "Customer": { "Email": "a@b.c", "Password": "p" } },
                  "users": [ { "Name": "x", "Token": "t1" }, { "Name": "y", "Token": "t2" } ],
                  "matrix": [ [ { "secret": 1 } ] ]
                }
                """;

            var result = RedactDefault(json);

            var customer = result.GetProperty("order").GetProperty("Customer");
            Assert.Equal("a@b.c", customer.GetProperty("Email").GetString());
            Assert.Equal("***", customer.GetProperty("Password").GetString());
            Assert.All(result.GetProperty("users").EnumerateArray(),
                u => Assert.Equal("***", u.GetProperty("Token").GetString()));
            Assert.Equal("***", result.GetProperty("matrix")[0][0].GetProperty("secret").GetString());
        }

        [Fact]
        public void Sensitive_Object_Value_Is_Replaced_Entirely()
        {
            var result = RedactDefault("""{ "Credentials": { "User": "u", "Pin": "1234" } }""");

            Assert.Equal("***", result.GetProperty("Credentials").GetString());
        }

        [Fact]
        public void Null_Sensitive_Value_Stays_Null()
        {
            var result = RedactDefault("""{ "Password": null }""");

            Assert.Equal(JsonValueKind.Null, result.GetProperty("Password").ValueKind);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("\"just a string\"")]
        [InlineData("42")]
        [InlineData("{ not json")]
        public void Non_Object_Or_Invalid_Json_Is_Returned_Unchanged(string json)
        {
            Assert.Equal(json, PayloadRedactor.Redact(json, DefaultKeywords));
        }

        [Fact]
        public void Payload_Without_Sensitive_Values_Is_Returned_Unchanged()
        {
            var json = "{\"Name\":\"x\"}";

            Assert.Same(json, PayloadRedactor.Redact(json, DefaultKeywords));
        }

        private static WartEvent CreateEvent(object request, object response)
            => new(request, response, "POST", "/api/test", "127.0.0.1");

        private static IServiceProvider Services(Action<WartOptions>? configure = null)
        {
            var services = new ServiceCollection();
            services.AddOptions<WartOptions>();
            if (configure is not null)
                services.Configure(configure);
            return services.BuildServiceProvider();
        }

        [Fact]
        public void Apply_Uses_Default_Options_When_None_Are_Registered()
        {
            var evt = CreateEvent(new { password = "p" }, new { Token = "t" });

            PayloadRedactor.Apply(evt, new ServiceCollection().BuildServiceProvider());

            Assert.Contains("\"***\"", evt.JsonRequestPayload);
            Assert.DoesNotContain("\"p\"", evt.JsonRequestPayload);
            Assert.DoesNotContain("\"t\"", evt.JsonResponsePayload);
        }

        [Fact]
        public void Apply_Uses_Configured_Keywords()
        {
            var evt = CreateEvent(new { TaxCode = "RSSMRA80A01H501U", Token = "t" }, new { });

            PayloadRedactor.Apply(evt, Services(o =>
            {
                o.SensitiveKeywords.Add("tax_code");
                o.SensitiveKeywords.Remove("token");
            }));

            var request = JsonDocument.Parse(evt.JsonRequestPayload).RootElement;
            Assert.Equal("***", request.GetProperty("TaxCode").GetString());
            Assert.Equal("t", request.GetProperty("Token").GetString());
        }

        [Fact]
        public void Apply_Does_Nothing_When_Redaction_Is_Disabled()
        {
            var evt = CreateEvent(new { Password = "p" }, new { });

            PayloadRedactor.Apply(evt, Services(o => o.RedactSensitiveData = false));

            Assert.Equal("p", JsonDocument.Parse(evt.JsonRequestPayload).RootElement.GetProperty("Password").GetString());
        }

        public sealed record Customer(string Name, [property: WartSensitive] string TaxCode, [property: WartSensitive] int? Pin);

        [Fact]
        public void WartSensitive_Properties_Are_Always_Redacted()
        {
            var evt = CreateEvent(new Customer("Mario", "RSSMRA80A01H501U", 1234), new Customer("Luigi", "X", null));

            // Disabling keyword redaction does not affect [WartSensitive].
            PayloadRedactor.Apply(evt, Services(o => o.RedactSensitiveData = false));

            var request = JsonDocument.Parse(evt.JsonRequestPayload).RootElement;
            Assert.Equal("Mario", request.GetProperty("Name").GetString());
            Assert.Equal("***", request.GetProperty("TaxCode").GetString());
            Assert.Equal("***", request.GetProperty("Pin").GetString());
            Assert.Equal("***", JsonDocument.Parse(evt.JsonResponsePayload).RootElement.GetProperty("TaxCode").GetString());
        }

        [Fact]
        public void WartSensitive_Properties_Are_Skipped_When_Deserializing()
        {
            var customer = SerializationHelper.Deserialize<Customer>("""{"Name":"a","TaxCode":"secret","Pin":1}""");

            Assert.NotNull(customer);
            Assert.Equal("a", customer.Name);
            Assert.Null(customer.TaxCode);
            Assert.Null(customer.Pin);
        }
    }
}

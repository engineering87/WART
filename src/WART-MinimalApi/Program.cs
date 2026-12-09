// (c) 2025 Francesco Del Re <francesco.delre.87@gmail.com>
// This code is licensed under MIT license (see LICENSE for details)
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi;
using WART_Core.Configuration;
using WART_Core.Enum;
using WART_Core.Middleware;
using WART_MinimalApi.Endpoints;

var builder = WebApplication.CreateBuilder(args);

// Sample signing key, shared with the WART-Client sample (appsettings.json "Key").
// In a real application read a random key of at least 32 bytes from a secret store.
const string SampleTokenKey = "dn3341fmcscscwe28419brhwbwgbss4t";

// Add the WART services with a JWT-authenticated hub.
// To test with the WART-Client sample, set "Port" to 50984 in its appsettings.json.
builder.Services.AddWartMiddleware(HubType.JwtAuthentication, SampleTokenKey);

// With Cookie authentication
//builder.Services.AddWartMiddleware(HubType.CookieAuthentication);

// Optional WART settings
builder.Services.Configure<WartOptions>(options =>
{
    // Maximum number of events waiting to be sent (oldest dropped when full)
    options.QueueCapacity = 5_000;

    // Generate events only for endpoints marked with IncludeInWart()
    //options.EndpointSelection = WartEndpointSelection.OptIn;

    // Additional names of sensitive values, replaced with "***" in events
    options.SensitiveKeywords.Add("taxcode");
});

// Register the Swagger generator (Minimal APIs need the endpoints API explorer)
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "WART-MinimalApi", Version = "v1" });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}

// Enable Swagger
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "WART-MinimalApi");
    c.RoutePrefix = string.Empty;
});

// Use the WART middleware: maps the JWT-authenticated hub at /warthub
app.UseWartMiddleware(HubType.JwtAuthentication);

// With Cookie authentication
//app.UseWartMiddleware(HubType.CookieAuthentication);

// Map all Minimal API endpoints
app.MapTestEndpoints();

app.Run();

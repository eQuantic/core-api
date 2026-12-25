using System.Text.Json;
using eQuantic.Core.Api.Error.Results;
using eQuantic.Core.Api.Extensions;
using eQuantic.Core.Api.Options;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace eQuantic.Core.Api.Tests.Middlewares;

/// <summary>
/// A request that is not well formed is the mistake of who sent it, and the framework says which one with the
/// status of its exception. The filter answers with it, and never with a 500.
/// </summary>
public class MalformedRequestTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>A parameter that refuses its request while it binds, with the status the request asks for.</summary>
    public sealed class Refused
    {
        public static ValueTask<Refused?> BindAsync(HttpContext context) =>
            throw new BadHttpRequestException("refused", int.Parse(context.Request.Query["status"].ToString()));
    }

    // In Production the framework answers this one itself, with no exception. In Development it throws.
    [Test]
    public async Task A_parameter_that_does_not_bind_is_a_bad_request(
        [Values("Development", "Production")] string environment)
    {
        await using var app = await StartAsync(environment);

        using var response = await app.GetTestClient().GetAsync("/number?value=abc");

        ((int)response.StatusCode).Should().Be(StatusCodes.Status400BadRequest);
    }

    [Test]
    public async Task A_binding_that_refuses_the_request_answers_with_its_own_status(
        [Values("Development", "Production")] string environment,
        [Values(StatusCodes.Status400BadRequest, StatusCodes.Status408RequestTimeout,
            StatusCodes.Status413PayloadTooLarge)] int status)
    {
        await using var app = await StartAsync(environment);

        await ShouldAnswerAsync(app, status, status, "refused");
    }

    [Test]
    public async Task A_mapping_of_the_host_wins_over_the_status_of_the_request()
    {
        await using var app = await StartAsync("Production",
            o => o.For<BadHttpRequestException>().Use(StatusCodes.Status422UnprocessableEntity, "mapped"));

        await ShouldAnswerAsync(app, StatusCodes.Status400BadRequest, StatusCodes.Status422UnprocessableEntity, "mapped");
    }

    [Test]
    public async Task The_mapping_of_Exception_leaves_the_status_of_the_request()
    {
        await using var app = await StartAsync("Production",
            o => o.For<Exception>().Use(StatusCodes.Status503ServiceUnavailable, "fallback"));

        await ShouldAnswerAsync(app, StatusCodes.Status413PayloadTooLarge, StatusCodes.Status413PayloadTooLarge, "refused");
    }

    private static async Task<WebApplication> StartAsync(
        string environment,
        Action<ExceptionFilterOptions>? options = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = environment,
            // No watch on the settings files: one per application stalls these tests on a busy machine.
            Args = ["--hostBuilder:reloadConfigOnChange=false"],
        });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddExceptionFilter(options);

        var app = builder.Build();
        app.UseExceptionFilter();
        app.MapGet("/number", (int value) => value);
        app.MapGet("/refused", (Refused refused) => Results.Ok());

        await app.StartAsync();
        return app;
    }

    private static async Task ShouldAnswerAsync(WebApplication app, int refusedWith, int status, string message)
    {
        using var response = await app.GetTestClient().GetAsync($"/refused?status={refusedWith}");
        var body = await response.Content.ReadAsStringAsync();

        ((int)response.StatusCode).Should().Be(status, body);
        JsonSerializer.Deserialize<ErrorResult>(body, Json)!.Message.Should().Be(message);
    }
}

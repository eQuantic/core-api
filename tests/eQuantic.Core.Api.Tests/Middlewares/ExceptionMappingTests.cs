using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Authentication;
using System.Text.Json;
using eQuantic.Core.Api.Error.Results;
using eQuantic.Core.Api.Extensions;
using eQuantic.Core.Api.Options;
using eQuantic.Core.Exceptions;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace eQuantic.Core.Api.Tests.Middlewares;

/// <summary>
/// Which mapping of a host answers an exception, asked over HTTP: the closest type wins, whatever the order of
/// registration, and an answer belongs to the request that failed.
/// </summary>
public class ExceptionMappingTests
{
    private const int BaseStatus = StatusCodes.Status418ImATeapot;
    private const int DerivedStatus = StatusCodes.Status409Conflict;
    private const int FallbackStatus = StatusCodes.Status503ServiceUnavailable;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private class BaseError(string message) : Exception(message);

    private class DerivedError(string message) : BaseError(message);

    private class MostDerivedError(string message) : DerivedError(message);

    [Test]
    public async Task A_mapping_answers_the_type_it_names()
    {
        await using var app = await StartAsync(o => o.For<BaseError>().Use(BaseStatus, "mapped"),
            () => new BaseError("thrown"));

        await ShouldAnswerAsync(app, BaseStatus, "mapped");
    }

    [Test]
    public async Task A_mapping_answers_the_types_that_derive_from_the_one_it_names()
    {
        await using var app = await StartAsync(o => o.For<BaseError>().Use(BaseStatus, "mapped"),
            () => new DerivedError("thrown"));

        await ShouldAnswerAsync(app, BaseStatus, "mapped");
    }

    [Test]
    public async Task A_factory_receives_the_derived_exception()
    {
        await using var app = await StartAsync(
            o => o.For<BaseError>().Use(ex => new ExceptionResult(BaseStatus, $"{ex.GetType().Name}: {ex.Message}")),
            () => new MostDerivedError("thrown"));

        await ShouldAnswerAsync(app, BaseStatus, "MostDerivedError: thrown");
    }

    [Test]
    public async Task A_mapping_does_not_answer_the_base_of_the_type_it_names()
    {
        await using var app = await StartAsync(o => o.For<DerivedError>().Use(DerivedStatus, "mapped"),
            () => new BaseError("thrown"));

        await ShouldAnswerAsync(app, StatusCodes.Status500InternalServerError, "thrown");
    }

    [Test]
    public async Task A_factory_is_not_called_with_the_base_of_the_type_it_names()
    {
        await using var app = await StartAsync(
            o => o.For<DerivedError>().Use(ex => new ExceptionResult(DerivedStatus, ex.Message)),
            () => new BaseError("thrown"));

        await ShouldAnswerAsync(app, StatusCodes.Status500InternalServerError, "thrown");
    }

    [Test]
    public async Task The_exact_type_wins_over_its_base_in_any_order([Values] bool baseFirst)
    {
        await using var app = await StartAsync(o => RegisterBoth(o, baseFirst), () => new DerivedError("thrown"));

        await ShouldAnswerAsync(app, DerivedStatus, "derived");
    }

    [Test]
    public async Task The_nearest_base_wins_over_a_farther_one_in_any_order([Values] bool baseFirst)
    {
        await using var app = await StartAsync(o => RegisterBoth(o, baseFirst), () => new MostDerivedError("thrown"));

        await ShouldAnswerAsync(app, DerivedStatus, "derived");
    }

    [Test]
    public async Task A_mapping_of_a_base_comes_before_the_status_the_library_gives()
    {
        await using var app = await StartAsync(
            o => o.For<EntityNotFoundException>().Use(StatusCodes.Status410Gone, "mapped"),
            () => new EntityNotFoundException<int>(7));

        await ShouldAnswerAsync(app, StatusCodes.Status410Gone, "mapped");
    }

    private static readonly Exception[] Unknown =
    [
        new("thrown"),
        new BaseError("thrown"),
        new AggregateException(new BaseError("thrown")),
        new HttpRequestException("thrown"),
    ];

    [TestCaseSource(nameof(Unknown))]
    public async Task The_mapping_of_Exception_answers_what_nothing_else_does(Exception exception)
    {
        await using var app = await StartAsync(o => o.For<Exception>().Use(FallbackStatus, "fallback"), () => exception);

        await ShouldAnswerAsync(app, FallbackStatus, "fallback");
    }

    private static readonly TestCaseData[] Known =
    [
        new(new AuthenticationException("thrown"), StatusCodes.Status401Unauthorized),
        new(new ForbiddenAccessException("thrown"), StatusCodes.Status403Forbidden),
        new(new EntityNotFoundException<int>(7), StatusCodes.Status404NotFound),
        new(new AggregateException(new EntityNotFoundException<int>(7)), StatusCodes.Status404NotFound),
        new(new HttpRequestException("thrown", null, HttpStatusCode.BadGateway), StatusCodes.Status502BadGateway),
    ];

    [TestCaseSource(nameof(Known))]
    public async Task The_mapping_of_Exception_leaves_the_statuses_the_library_gives(Exception exception, int expected)
    {
        await using var app = await StartAsync(o => o.For<Exception>().Use(FallbackStatus, "fallback"), () => exception);

        using var response = await app.GetTestClient().GetAsync("/fail");

        ((int)response.StatusCode).Should().Be(expected);
    }

    [Test]
    public async Task The_mapping_of_Exception_comes_after_any_other_in_any_order([Values] bool exceptionFirst)
    {
        await using var app = await StartAsync(o =>
        {
            if (exceptionFirst) o.For<Exception>().Use(FallbackStatus, "fallback");
            o.For<BaseError>().Use(BaseStatus, "base");
            if (!exceptionFirst) o.For<Exception>().Use(FallbackStatus, "fallback");
        }, () => new DerivedError("thrown"));

        await ShouldAnswerAsync(app, BaseStatus, "base");
    }

    /// <summary>
    /// An answer kept on the shared options is overwritten between its write and its read in about one request of
    /// two thousand, so it takes many of them to see it. The test after this one needs no luck.
    /// </summary>
    [Test]
    public async Task Requests_that_fail_together_answer_with_their_own_message()
    {
        const int clients = 32;
        const int requests = 40_000;
        await using var app = await StartAsync(
            o => o.For<BaseError>().Use(ex => new ExceptionResult(BaseStatus, ex.Message)),
            context => new BaseError(context.Request.Query["id"].ToString()));
        var client = app.GetTestClient();
        var asked = 0;
        var crossed = new ConcurrentQueue<string>();

        await Task.WhenAll(Enumerable.Range(0, clients).Select(_ => Task.Run(async () =>
        {
            while (crossed.IsEmpty && Interlocked.Increment(ref asked) is var id && id <= requests)
            {
                var answered = await GetMessageAsync(client, $"{id}");
                if (answered != $"{id}")
                    crossed.Enqueue($"request {id} was answered with the message of {answered}");
            }
        })));

        crossed.Should().BeEmpty();
    }

    [Test]
    public async Task An_answer_is_not_kept_for_the_next_request()
    {
        await using var app = await StartAsync(
            o => o.For<BaseError>().Use(ex => ex.Message == "first" ? new ExceptionResult(BaseStatus, "first") : null!),
            context => new BaseError(context.Request.Query["id"].ToString()));
        var client = app.GetTestClient();

        (await GetMessageAsync(client, "first")).Should().Be("first");
        (await GetMessageAsync(client, "second")).Should().NotBe("first");
    }

    private static void RegisterBoth(ExceptionFilterOptions options, bool baseFirst)
    {
        if (baseFirst) options.For<BaseError>().Use(BaseStatus, "base");
        options.For<DerivedError>().Use(DerivedStatus, "derived");
        if (!baseFirst) options.For<BaseError>().Use(BaseStatus, "base");
    }

    private static Task<WebApplication> StartAsync(Action<ExceptionFilterOptions> options, Func<Exception> thrown) =>
        StartAsync(options, _ => thrown());

    private static async Task<WebApplication> StartAsync(
        Action<ExceptionFilterOptions> options,
        Func<HttpContext, Exception> thrown)
    {
        // No watch on the settings files: one per application stalls these tests on a busy machine.
        var builder = WebApplication.CreateBuilder(["--hostBuilder:reloadConfigOnChange=false"]);
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddExceptionFilter(options);

        var app = builder.Build();
        app.UseExceptionFilter();
        app.MapGet("/fail", (HttpContext context) => { throw thrown(context); });

        await app.StartAsync();
        return app;
    }

    private static async Task ShouldAnswerAsync(WebApplication app, int status, string message)
    {
        using var response = await app.GetTestClient().GetAsync("/fail");
        var body = await response.Content.ReadAsStringAsync();

        ((int)response.StatusCode).Should().Be(status, body);
        JsonSerializer.Deserialize<ErrorResult>(body, Json)!.Message.Should().Be(message);
    }

    private static async Task<string?> GetMessageAsync(HttpClient client, string id)
    {
        using var response = await client.GetAsync($"/fail?id={id}");
        return (await response.Content.ReadFromJsonAsync<ErrorResult>())!.Message;
    }
}

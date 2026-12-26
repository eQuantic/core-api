using System.Net;
using eQuantic.Core.Api.Extensions;
using eQuantic.Core.Application.Querying;
using eQuantic.Core.Domain.Entities;
using eQuantic.Core.Domain.Entities.Requests;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace eQuantic.Core.Api.Tests.Binding;

public class ProbeEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Total { get; set; }
    private string Secret { get; set; } = "s3cret";
}

[ApiController]
public class BindingProbeController : ControllerBase
{
    [HttpGet("/mvc-envelope")]
    public IActionResult Get([FromQuery] PagedListRequest<ProbeEntity> request) =>
        Ok(new
        {
            filters = request.FilterBy?.Count ?? 0,
            sorts = request.OrderBy?.Count ?? 0,
            predicate = request.GetFilterPredicate()?.ToString() ?? "none",
        });
}

/// <summary>
/// Empirical proof of the v3 binding story: the typed collections must bind from the query
/// string in BOTH pipelines without any external model binder package.
/// </summary>
public class QueryCollectionBindingTests
{
    private static async Task<HttpClient> BuildAppAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(BindingProbeController).Assembly);

        builder.Services.AddExceptionFilter();

        var app = builder.Build();
        app.UseExceptionFilter();
        app.MapControllers();
        app.MapGet("/query", ([AsParameters] PagedListRequest<ProbeEntity> request) =>
        {
            _ = request.ToQueryOptions();
            return Results.Ok();
        });
        app.MapGet("/minimal-envelope", ([AsParameters] PagedListRequest<ProbeEntity> request) =>
            Results.Ok(new
            {
                filters = request.FilterBy?.Count ?? 0,
                sorts = request.OrderBy?.Count ?? 0,
            }));
        app.MapGet("/direct", (FilteringCollection<ProbeEntity> filterBy, SortingCollection<ProbeEntity> orderBy) =>
            Results.Ok(new { filters = filterBy.Count, sorts = orderBy.Count }));

        await app.StartAsync();
        return app.GetTestClient();
    }

    [Test]
    public async Task Minimal_api_envelope_binds_filter_and_sort_collections()
    {
        var client = await BuildAppAsync();

        var response = await client.GetAsync("/minimal-envelope?filterBy=total:gt(100)&orderBy=name:desc");
        var body = await response.Content.ReadAsStringAsync();

        response.IsSuccessStatusCode.Should().BeTrue(body);
        body.Should().Contain("\"filters\":1").And.Contain("\"sorts\":1");
    }

    [Test]
    public async Task Mvc_envelope_binds_filter_and_sort_collections()
    {
        var client = await BuildAppAsync();

        var response = await client.GetAsync("/mvc-envelope?filterBy=total:gt(100)&orderBy=name:desc");
        var body = await response.Content.ReadAsStringAsync();

        response.IsSuccessStatusCode.Should().BeTrue(body);
        body.Should().Contain("\"filters\":1").And.Contain("\"sorts\":1");
        body.Should().Contain("Total").And.Contain("100");
    }

    [TestCase("filterBy=total:gt(100)&orderBy=name:desc", 1, 1)]
    [TestCase("filterBy=&orderBy=", 0, 0)]
    [TestCase("", 0, 0)]
    public async Task Direct_parameters_bind_filter_and_sort_collections(string query, int filters, int sorts)
    {
        var client = await BuildAppAsync();

        var response = await client.GetAsync($"/direct?{query}");
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        body.Should().Contain($"\"filters\":{filters}").And.Contain($"\"sorts\":{sorts}");
    }

    // Dropping what it cannot read would answer with every row, as if the client had asked for no filter.
    [Test]
    public async Task A_filter_or_a_sort_that_cannot_be_read_is_a_bad_request_however_it_binds(
        [Values("/direct", "/minimal-envelope", "/mvc-envelope")] string path,
        [Values("filterBy=total:nope(100)", "orderBy=name:sideways")] string query)
    {
        var client = await BuildAppAsync();

        var response = await client.GetAsync($"{path}?{query}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
    }

    // The client asked for what it may not, or for what is not there: its mistake, and never the server's.
    [TestCase("filterBy=secret:sw(s)")]
    [TestCase("filterBy=nothing:eq(1)")]
    [TestCase("filterBy=total:gt(abc)")]
    [TestCase("orderBy=secret:desc")]
    [TestCase("orderBy=getHashCode():desc")]
    public async Task A_query_string_that_reaches_too_far_is_a_bad_request(string query)
    {
        var client = await BuildAppAsync();

        var response = await client.GetAsync($"/query?{query}");
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, body);
        body.Should().NotContain("s3cret");
    }

    [Test]
    public async Task A_query_string_within_reach_is_answered()
    {
        var client = await BuildAppAsync();

        var response = await client.GetAsync("/query?filterBy=total:gt(100),name.toLower():ct(a)&orderBy=name:desc");

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }
}

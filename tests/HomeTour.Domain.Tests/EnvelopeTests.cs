using System.Text.Json;
using HomeTour.Api.Common;
using HomeTour.Api.Filters;
using HomeTour.Api.Middleware;
using HomeTour.Application.Common.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace HomeTour.Domain.Tests;

public class EnvelopeTests
{
    private sealed class Env(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "t";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    // Runs the exception middleware (optionally with the 401/403 envelope middleware inside it).
    private static async Task<(int Status, JsonElement Body)> Run(
        RequestDelegate next, string env = "Production", bool wrapStatus = false)
    {
        var ctx = new DefaultHttpContext();
        ctx.Response.Body = new MemoryStream();
        RequestDelegate inner = wrapStatus ? new StatusCodeEnvelopeMiddleware(next).Invoke : next;
        var mw = new ExceptionMiddleware(inner, NullLogger<ExceptionMiddleware>.Instance, new Env(env));
        await mw.Invoke(ctx);
        ctx.Response.Body.Position = 0;
        var doc = JsonDocument.Parse(ctx.Response.Body);
        return (ctx.Response.StatusCode, doc.RootElement.Clone());
    }

    [Fact]
    public async Task NotFound_maps_to_404_1005()
    {
        var (status, body) = await Run(_ => throw new NotFoundException());
        status.Should().Be(404);
        body.GetProperty("code").GetInt32().Should().Be(1005);
        body.GetProperty("success").GetBoolean().Should().BeFalse();
        body.GetProperty("message").GetString().Should().Be("Không tìm thấy dữ liệu!");
    }

    [Fact]
    public async Task Validation_maps_to_400_1001_with_field_errors()
    {
        var errors = new Dictionary<string, string[]> { ["name"] = ["Bắt buộc"] };
        var (status, body) = await Run(_ => throw new ValidationException(errors));
        status.Should().Be(400);
        body.GetProperty("code").GetInt32().Should().Be(1001);
        body.GetProperty("errors").GetProperty("name")[0].GetString().Should().Be("Bắt buộc");
    }

    [Fact]
    public async Task Conflict_maps_to_409_1002_with_payload()
    {
        var (status, body) = await Run(_ => throw new ConflictException("x", new[] { "INV-1" }));
        status.Should().Be(409);
        body.GetProperty("code").GetInt32().Should().Be(1002);
        body.GetProperty("errors")[0].GetString().Should().Be("INV-1");
    }

    [Fact]
    public async Task Unhandled_in_production_hides_details()
    {
        var (status, body) = await Run(_ => throw new InvalidOperationException("secret"));
        status.Should().Be(500);
        body.GetProperty("code").GetInt32().Should().Be(1500);
        body.GetProperty("message").GetString().Should().Be(ExceptionMiddleware.GenericServerMessage);
        body.GetProperty("errors").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Unhandled_in_development_includes_details_but_no_stack_trace()
    {
        var (_, body) = await Run(_ => throw new InvalidOperationException("secret"), "Development");
        body.GetProperty("errors").GetProperty("detail").GetString().Should().Be("secret");
        body.GetRawText().Should().NotContain("   at ");
    }

    [Theory]
    [InlineData(401, 1003)]
    [InlineData(403, 1004)]
    public async Task Empty_401_403_are_enveloped(int http, int code)
    {
        var (status, body) = await Run(c => { c.Response.StatusCode = http; return Task.CompletedTask; }, wrapStatus: true);
        status.Should().Be(http);
        body.GetProperty("code").GetInt32().Should().Be(code);
        body.GetProperty("success").GetBoolean().Should().BeFalse();
    }

    private static ResultExecutingContext Ctx(IActionResult result) => new(
        new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()),
        [], result, new object());

    [Fact]
    public void ResultFilter_wraps_plain_values()
    {
        var ctx = Ctx(new OkObjectResult(new { a = 1 }));
        new EnvelopeResultFilter().OnResultExecuting(ctx);
        var wrapped = ((ObjectResult)ctx.Result).Value.Should().BeOfType<ApiResponse>().Subject;
        wrapped.Code.Should().Be(0);
        wrapped.Success.Should().BeTrue();
        wrapped.Message.Should().Be("Success");
    }

    [Fact]
    public void ResultFilter_leaves_enveloped_and_non_object_results()
    {
        var env = new ObjectResult(ApiResponse.Fail(1001, "x"));
        var ctx = Ctx(env);
        new EnvelopeResultFilter().OnResultExecuting(ctx);
        ctx.Result.Should().BeSameAs(env);

        var nc = new NoContentResult();
        var ctx2 = Ctx(nc);
        new EnvelopeResultFilter().OnResultExecuting(ctx2);
        ctx2.Result.Should().BeSameAs(nc);
    }
}

using System.Net.Mime;
using System.Security.Authentication;
using eQuantic.Core.Api.Error.Results;
using eQuantic.Core.Api.Options;
using eQuantic.Core.Exceptions;
using eQuantic.Linq.Expressions;
using eQuantic.Linq.Web;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace eQuantic.Core.Api.Middlewares;

public class ExceptionMiddleware : IMiddleware
{
    private readonly ExceptionFilterOptions _options;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<ExceptionMiddleware> _logger;
    
    public ExceptionMiddleware(ExceptionFilterOptions options, ILoggerFactory loggerFactory, IHostEnvironment environment)
    {
        _options = options;
        _environment = environment;
        _logger = loggerFactory.CreateLogger<ExceptionMiddleware>();
    }
    
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        try 
        { 
            await next(context);
        } 
        catch (Exception ex) 
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        context.Response.ContentType = MediaTypeNames.Application.Json;
        var exceptionResult = CreateExceptionResult(exception);
        
        context.Response.StatusCode = exceptionResult.HttpStatusCode;
        
        var response = CreateErrorResult(exceptionResult, exception);

        if(context.Response.StatusCode == StatusCodes.Status500InternalServerError)
            _logger.LogError(0, exception, exceptionResult.Message);
        
        await context.Response.WriteAsJsonAsync(response);
    }

    private ExceptionResult CreateExceptionResult(Exception exception)
    {
        // An aggregate that holds a single exception, at any depth, stands for it.
        var cause = exception is AggregateException && exception.GetBaseException() is var single and not AggregateException
            ? single
            : exception;

        return _options.FindClosest(exception.GetType())?.GetResult(exception)
               ?? CreateKnownExceptionResult(cause)
               ?? _options.FindLastResort()?.GetResult(exception)
               ?? new ExceptionResult(StatusCodes.Status500InternalServerError, cause.Message);
    }

    /// <summary>The status the library gives an exception, or null when it has none for it.</summary>
    private static ExceptionResult? CreateKnownExceptionResult(Exception exception)
    {
        return exception switch
        {
            AuthenticationException ex => new ExceptionResult(StatusCodes.Status401Unauthorized, ex.Message),
            EntityNotFoundException ex => new ExceptionResult(StatusCodes.Status404NotFound, ex.Message),
            NoDataFoundException ex => new ExceptionResult(StatusCodes.Status404NotFound, ex.Message),
            DependencyNotFoundException ex => new ExceptionResult(StatusCodes.Status404NotFound, ex.Message),
            ForbiddenAccessException ex => new ExceptionResult(StatusCodes.Status403Forbidden, ex.Message),
            InvalidEntityReferenceException ex => new ExceptionResult(StatusCodes.Status400BadRequest, ex.Message),
            InvalidEntityRequestException ex => new ExceptionResult(StatusCodes.Status400BadRequest, ex.Message, ex.Errors),
            // A filterBy or an orderBy that is not well written, or names what a query string may not reach.
            ExpressionSerializationException ex => new ExceptionResult(StatusCodes.Status400BadRequest, ex.Message),
            QueryStringParseException ex => new ExceptionResult(StatusCodes.Status400BadRequest, ex.Message),
            // A request that is not well formed, or too large, or too slow: the framework says which with the status.
            BadHttpRequestException ex => new ExceptionResult(ex.StatusCode, ex.Message),
            HttpRequestException { StatusCode: { } status } ex => new ExceptionResult((int)status, ex.Message),
            _ => null
        };
    }

    private ErrorResult CreateErrorResult(ExceptionResult result, Exception exception)
    {
        var details = _environment.IsDevelopment() ? exception.StackTrace : null;
        return new ErrorResult(exception.GetType().Name, result.Message, result.Errors, details);
    }
}
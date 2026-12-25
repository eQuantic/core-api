namespace eQuantic.Core.Api.Options;

public class ExceptionResultOptions
{
    protected readonly ExceptionFilterOptions Options;
    protected ExceptionResult Result = new();
    protected Func<Exception, ExceptionResult>? Generator;
    public ExceptionResultOptions(ExceptionFilterOptions options)
    {
        Options = options;
    }

    public ExceptionFilterOptions Use(int httpStatusCode, string message)
    {
        Result = new ExceptionResult(httpStatusCode, message);
        return Options;
    }
    
    public ExceptionFilterOptions UseDefault()
    {
        return Options;
    }

    /// <summary>
    /// The answer to an exception. It is not kept here: every request shares these options.
    /// </summary>
    internal ExceptionResult GetResult(Exception exception) => Generator?.Invoke(exception) ?? Result;
}

public class ExceptionResultOptions<TException> : ExceptionResultOptions where TException : Exception
{
    public ExceptionResultOptions(ExceptionFilterOptions options) : base(options)
    {
    }
    
    public ExceptionFilterOptions Use(Func<TException, ExceptionResult> opt)
    {
        Generator = (ex) => opt.Invoke((TException)ex);
        return Options;
    }
}
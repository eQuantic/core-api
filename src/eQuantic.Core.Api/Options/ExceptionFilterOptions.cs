namespace eQuantic.Core.Api.Options;

public class ExceptionFilterOptions
{
    private readonly Dictionary<Type, ExceptionResultOptions> _options = new();

    /// <summary>
    /// Maps an exception, and every exception that derives from it, to the answer the returned options set.
    /// The closest mapping wins, whatever the order of registration: the one of the exception's own type, or
    /// else the one of the nearest type it derives from. It comes before the status the library gives.
    /// </summary>
    /// <remarks>
    /// <c>For&lt;Exception&gt;()</c> is the last resort. It answers the exceptions that no other mapping answers
    /// and the library gives no status to, so it replaces the 500 and never a status such as 400 or 404.
    /// </remarks>
    /// <typeparam name="TException">The exception to map</typeparam>
    /// <returns>The options that set the answer</returns>
    public ExceptionResultOptions<TException> For<TException>() where TException : Exception
    {
        var resultOptions = new ExceptionResultOptions<TException>(this);
        var type = typeof(TException);
        _options[type] = resultOptions;
        return resultOptions;
    }

    public Dictionary<Type, ExceptionResultOptions> GetOptions() => _options;

    /// <summary>
    /// The closest mapping for a type of exception, without the one of <see cref="Exception"/>, which only
    /// <see cref="FindLastResort"/> gives.
    /// </summary>
    internal ExceptionResultOptions? FindClosest(Type exceptionType)
    {
        for (var type = exceptionType; type != null && type != typeof(Exception); type = type.BaseType)
        {
            if (_options.TryGetValue(type, out var options))
                return options;
        }

        return null;
    }

    internal ExceptionResultOptions? FindLastResort() => _options.GetValueOrDefault(typeof(Exception));
}


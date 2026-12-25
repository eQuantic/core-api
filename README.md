# eQuantic.Core.Api Library

The **eQuantic Core API** provides all the implementation needed to publish standard APIs.

## What's new in v6.0

- **No IoC container.** The package registers through `Microsoft.Extensions.DependencyInjection` only, and
  no longer brings Lamar (nor JasperFx, Spectre.Console and Polly with it).
- **`AddEndpointModules` takes an `IServiceCollection`**, not Lamar's `ServiceRegistry`:
  `builder.Services.AddEndpointModules(typeof(Program).Assembly)`. See [Endpoint modules](#endpoint-modules).
- **core-ddd 7.0**: `eQuantic.Core.Application` and `eQuantic.Core.Exceptions` 7.0.0.

Upgrading from 5.x:

- Replace `registry.AddEndpointModules(assembly)` on a `ServiceRegistry` with
  `services.AddEndpointModules(assembly)` on the `IServiceCollection`. If you still use Lamar's container
  for other reasons, reference `Lamar` yourself: it no longer comes through this package.
- With no assembly given, modules are looked for in the **entry assembly**. 5.x scanned every assembly in
  the application's directory, so pass the assemblies explicitly when your modules live elsewhere.
- 5.x also registered every other concrete type of the scanned assemblies against its first interface, as
  a side effect of Lamar's scan. 6.0 registers the endpoint modules only, so register any service that
  relied on that yourself.

## Endpoint modules

An endpoint module maps one feature's minimal-API endpoints:

```csharp
public sealed class OrdersModule : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/v1/orders/{id}", GetById);
    }
}
```

Register the modules of an assembly, then map them all:

```csharp
builder.Services.AddEndpointModules(typeof(Program).Assembly); // every concrete IEndpointModule in it
var app = builder.Build();
app.MapModules();
```

`AddEndpointModules` takes any number of assemblies, defaults to the entry assembly, skips abstract types and
types with open generic parameters (a module nested in a generic class among them), and registers nothing twice
when it is called again.

## Query strings that are refused

`filterBy` and `orderBy` name public members and call methods that only compute. One that names anything else, or
has a value that does not fit the member, is answered with **400** by the exception filter
(`AddExceptionFilter` and `UseExceptionFilter`), and is not logged as an error of the server. To let clients call a
method of your own, pass the same options when the request becomes a query:

```csharp
var allowed = new QueryStringOptions().AllowMethods(typeof(OrderData), nameof(OrderData.IsLate));
var page = await repository.GetPagedAsync(request.ToQueryOptions(allowed), request.ToPageRequest());
```

## Exceptions a host maps

The exception filter has a status for the exceptions of `eQuantic.Core.Exceptions` and for a few of .NET's, and answers
any other with a **500**. A host maps its own, or changes the answer of one the filter knows:

```csharp
builder.Services.AddExceptionFilter(options =>
{
    options.For<OrderException>().Use(ex => new ExceptionResult(StatusCodes.Status422UnprocessableEntity, ex.Message));
    options.For<OrderLockedException>().Use(StatusCodes.Status409Conflict, "The order is being changed.");
    options.For<Exception>().Use(StatusCodes.Status500InternalServerError, "Something went wrong.");
});

app.UseExceptionFilter();
```

- A mapping answers the exception it names **and every exception that derives from it**, never a base of it.
- The **closest** mapping wins, whatever the order of registration: the one of the exception's own type, or else the
  one of the nearest type it derives from. An `OrderLockedException` that derives from `OrderException` is a 409 here.
- A mapping comes before the status the filter gives, so `For<EntityNotFoundException>()` replaces the 404.
- `For<Exception>()` is the **last resort**. It answers what no other mapping answers and the filter has no status for,
  so it replaces the 500 and never a status such as 400 or 404. An `HttpRequestException` keeps the status it carries,
  and is left to the last resort when it carries none.
- A **request that is not well formed** keeps the status the framework gives it: `BadHttpRequestException` is answered with
  its own `StatusCode`, a 400 for a parameter that does not bind and a 413 for a body that is too large. Outside
  Development a Minimal API answers a parameter that does not bind by itself, with no exception and no body, so no mapping
  sees it unless `RouteHandlerOptions.ThrowOnBadRequest` is on.
- A `filterBy` or an `orderBy` that cannot be read, such as `filterBy=total:nope(100)`, is a 400 whichever way it binds:
  directly, with `[FromQuery]`, or inside a request with `[AsParameters]`. Until 6.6 the direct form dropped it, and the
  request ran with no filter.
- Only an answer with status 500 is logged as an error, so a last resort with another status leaves no trace in the log.

Until 6.5 the inheritance was read backwards: a mapping answered the bases of its exception and not the ones that derive
from it, and `For<Exception>()` answered `System.Exception` itself alone.

## What's new in v2.0

- **.NET 8 & .NET 10** (net6/net9 dropped — end of life).
- **eQuantic.Linq v3**: `PagedListRequest<TEntity>` now binds `filterBy`/`orderBy` into typed,
  serializable collections (`FilteringCollection<TEntity>` / `SortingCollection<TEntity>`) using
  the [v3 query syntax](https://github.com/eQuantic/core-linq/blob/main/docs/query-string-syntax.md);
  Swagger documents the filter grammar and the entity's real member paths automatically
  (`eQuantic.Linq.Web.Swashbuckle`). The `eQuantic.Core.Mvc` binders are no longer needed.
- `IWithReferenceId<TDataEntity, TKey>.GetReferenceFilter()` now returns a plain
  `Expression<Func<TDataEntity, bool>>` (provider-agnostic) instead of the v2 `IFiltering`.
- **Automated releases** with semantic-release (see [docs/releasing.md](docs/releasing.md)).

To install **eQuantic.Core.Api**, run the following command in the [Package Manager Console](https://docs.nuget.org/docs/start-here/using-the-package-manager-console)
```dos
Install-Package eQuantic.Core.Api
```

## Example of implementation

### The data entities
```csharp
[Table("orders")]
public class OrderData : EntityDataBase
{
    [Key]
    public string Id { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    
    public virtual ICollection<OrderItemData> Items { get; set; } = new HashSet<OrderItemData>();
}

[Table("orderItems")]
public class OrderItemData : EntityDataBase, IWithReferenceId<OrderItemData, int>
{
    [Key]
    public int Id { get; set; }
    public int OrderId { get; set; }
    
    [ForeignKey(nameof(OrderId))]
    public virtual OrderData? Order { get; set; }
    
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;
}
```

### The models
```csharp
public class Order
{
    public string Id { get; set; } = string.Empty;
    public DateTime Date { get; set; }
}

public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string Name { get; set; } = string.Empty;
}
```

### The request models
```csharp
public class OrderRequest
{
    public DateTime? Date { get; set; }
}

public class OrderItemRequest
{
    public string? Name { get; set; }
}
```
### The mappers

```csharp
public class OrderMapper : IMapper<OrderData, Order>, IMapper<OrderRequest, OrderData>
{
    public Order? Map(OrderData? source)
    {
        return Map(source, new Order());
    }

    public Order? Map(OrderData? source, Order? destination)
    {
        if (source == null)
        {
            return null;
        }

        if (destination == null)
        {
            return Map(source);
        }

        destination.Id = source.Id;
        destination.Date = source.Date;

        return destination;
    }

    public OrderData? Map(OrderRequest? source)
    {
        return Map(source, new OrderData());
    }

    public OrderData? Map(OrderRequest? source, OrderData? destination)
    {
        if (source == null)
        {
            return null;
        }

        if (destination == null)
        {
            return Map(source);
        }
        
        destination.Date = source.Date ?? DateTime.UtcNow;

        return destination;
    }
}
```
### The services
```csharp
public interface IOrderService : IApplicationService
{
    
}

[MapCrudEndpoints]
public class OrderService : IOrderService
{
    private readonly IMapperFactory _mapperFactory;
    private readonly ILogger<ExampleService> _logger;
    private readonly IAsyncQueryableRepository<IQueryableUnitOfWork, OrderData, int> _repository;
    
    public OrderService(
        IApplicationContext<int> applicationContext,
        IQueryableUnitOfWork unitOfWork, 
        IMapperFactory mapperFactory, 
        ILogger<OrderService> logger)
    {
        _mapperFactory = mapperFactory;
        _logger = logger;
        _repository = unitOfWork.GetAsyncQueryableRepository<IQueryableUnitOfWork, OrderData, int>();
    }
    
    public async Task<Order?> GetByIdAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var item = await _repository.GetAsync(orderId, cancellationToken: cancellationToken);

        if (item == null)
        {
            var ex = new EntityNotFoundException<int>(orderId);
            _logger.LogError(ex, "{ServiceName} - GetById: Entity of {EntityName} not found", GetType().Name,
                nameof(OrderData));
            throw ex;
        }

        var mapper = _mapperFactory.GetMapper<OrderData, Order>()!;
        var result = mapper.Map(item);
        
        return result;
    }
}
```

### The `Program.cs`

```csharp
var builder = WebApplication.CreateBuilder(args);
var assembly = typeof(Program).Assembly;

builder.Services.AddDbContext<ExampleDbContext>(opt =>
    opt.UseInMemoryDatabase("ExampleDb"));
        
builder.Services.AddQueryableRepositories<ExampleUnitOfWork>(opt =>
{
    opt.FromAssembly(assembly)
        .AddLifetime(ServiceLifetime.Scoped);
});

builder.Services
    .AddMappers(opt => opt.FromAssembly(assembly))
    .AddTransient<IExampleService, ExampleService>()
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    })
    .AddFilterModelBinder()
    .AddSortModelBinder();

builder.Services
    .AddEndpointsApiExplorer()
    .AddApiDocumentation(opt => opt.WithTitle("Example API"));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseApiDocumentation();
}

app.UseHttpsRedirection();
app.UseRouting();
app.MapControllers();
app.MapGet("orders/{id}", GetById);

app.Run();
return;

async Task<Results<Ok<Order>, NotFound>> GetById(
    [FromRoute] int id, 
    [FromServices] IOrderService service, 
    CancellationToken cancellationToken)
{
    var item = await service.GetByIdAsync(id, cancellationToken);
    if (item == null)
        return TypedResults.NotFound();

    return TypedResults.Ok(item);
}

```
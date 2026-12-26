# Changelog

## [6.7.0](https://github.com/eQuantic/core-api/compare/v6.6.0...v6.7.0) (2026-12-26)

### Features

* move to core-ddd 7.6 and refuse a filter that cannot be read ([#18](https://github.com/eQuantic/core-api/issues/18)) ([e164698](https://github.com/eQuantic/core-api/commit/e164698db264da6bd73ccb6ec9f29c9252dc4a3f))

## [6.6.0](https://github.com/eQuantic/core-api/compare/v6.5.0...v6.6.0) (2026-12-25)

### Features

* answer an exception with its closest mapping and a malformed request with its own status ([#17](https://github.com/eQuantic/core-api/issues/17)) ([d32a8b0](https://github.com/eQuantic/core-api/commit/d32a8b0fc62bba37dfaede46f5e7f7bba9b7b28e))

## [6.5.0](https://github.com/eQuantic/core-api/compare/v6.4.0...v6.5.0) (2026-12-25)

### Features

* move to core-ddd 7.5 and answer a refused query string with 400 ([#16](https://github.com/eQuantic/core-api/issues/16)) ([e2e8388](https://github.com/eQuantic/core-api/commit/e2e8388c0e85e02e0356723333d12ab7d62e497a))

## [6.4.0](https://github.com/eQuantic/core-api/compare/v6.3.0...v6.4.0) (2026-12-23)

### Features

* move to core-ddd 7.4 ([#15](https://github.com/eQuantic/core-api/issues/15)) ([36c237e](https://github.com/eQuantic/core-api/commit/36c237e5c45ccec82d5611bf54ae79106856bb6a))

## [6.3.0](https://github.com/eQuantic/core-api/compare/v6.2.1...v6.3.0) (2026-12-22)

### Features

* move to core-ddd 7.3 ([#14](https://github.com/eQuantic/core-api/issues/14)) ([e7188b9](https://github.com/eQuantic/core-api/commit/e7188b98d92c6baa4a84f2b117b2042c41de5e59)), closes [#13](https://github.com/eQuantic/core-api/issues/13)

## [6.2.1](https://github.com/eQuantic/core-api/compare/v6.2.0...v6.2.1) (2026-11-18)

### Bug Fixes

* **deps:** move to core-ddd 7.2.1 ([#12](https://github.com/eQuantic/core-api/issues/12)) ([31ba344](https://github.com/eQuantic/core-api/commit/31ba344ec6d2a1a6aa0c8b4288b05b2e4a21e7ce)), closes [#11](https://github.com/eQuantic/core-api/issues/11)

## [6.2.0](https://github.com/eQuantic/core-api/compare/v6.1.0...v6.2.0) (2026-11-18)

### Features

* move to core-ddd 7.2 ([#10](https://github.com/eQuantic/core-api/issues/10)) ([2ae087f](https://github.com/eQuantic/core-api/commit/2ae087ff958e44c0e33e10df1cb910b6080de49e)), closes [#9](https://github.com/eQuantic/core-api/issues/9)

## [6.1.0](https://github.com/eQuantic/core-api/compare/v6.0.0...v6.1.0) (2026-11-15)

### Features

* move to core-ddd 7.1 ([#8](https://github.com/eQuantic/core-api/issues/8)) ([bcf9c05](https://github.com/eQuantic/core-api/commit/bcf9c05b4872c5efe15dcff295824da7a498ae50)), closes [#7](https://github.com/eQuantic/core-api/issues/7)

## [6.0.0](https://github.com/eQuantic/core-api/compare/v5.0.0...v6.0.0) (2026-11-15)

### ⚠ BREAKING CHANGES

* the ServiceRegistry overload of AddEndpointModules is gone, and Lamar no longer comes through this package. With no assembly given, modules are looked for in the entry assembly instead of every assembly in the application's directory, and other concrete types are no longer registered against their first interface as a side effect of the scan.

### Features

* endpoint modules on IServiceCollection, without Lamar, on core-ddd 7.0 ([#6](https://github.com/eQuantic/core-api/issues/6)) ([bfc7571](https://github.com/eQuantic/core-api/commit/bfc757144c620016611d0a31428b5c1185ad13b6))

## [5.0.0](https://github.com/eQuantic/core-api/compare/v4.0.0...v5.0.0) (2026-11-14)

### ⚠ BREAKING CHANGES

* core-api now depends on core-ddd 6.0, which crosses two majors: EntityBase<TKey> compares by identity instead of by reference (5.0), and the repositories come from eQuantic.Core.Data 7.0, which changes what some existing calls do, such as a duplicate key surfacing as DuplicateKeyException at commit (6.0). Applications get both through core-api.

### Features

* move to core-ddd 6.0 and publish through trusted publishing ([#4](https://github.com/eQuantic/core-api/issues/4)) ([c3cffcf](https://github.com/eQuantic/core-api/commit/c3cffcf1bcdbaae50661eb6e73a3d8cf35f96215))

## [4.0.0](https://github.com/eQuantic/core-api/compare/v3.0.0...v4.0.0) (2026-07-22)

### ⚠ BREAKING CHANGES

* **datamodel:** DataModel now owns IEntity/IEntity<TKey>. Consumers must
upgrade eQuantic.Core.Data and eQuantic.Core.DataModel together — mixing this
DataModel with eQuantic.Core.Data <= 5.8 (which still defines IEntity) yields a
duplicate/ambiguous type (CS0433/CS0311). eQuantic.Core.Data 5.9 drops the
definition and forwards the type. The Api.Sample references core-data 5.8
directly and will bump to 5.9 as part of the coordinated upgrade.

### Features

* **datamodel:** own the IEntity contract and drop the dependency on eQuantic.Core.Data ([0edb843](https://github.com/eQuantic/core-api/commit/0edb843e601c4a7340ba77044f0dc2af0fdcd3e3))

## [3.0.0](https://github.com/eQuantic/core-api/compare/v2.1.0...v3.0.0) (2026-07-21)

### ⚠ BREAKING CHANGES

* repository resolution now uses the two-argument v5 contracts
(IAsyncQueryableRepository<TEntity, TKey>); consumers on the three-argument v4
form must drop the TUnitOfWork type argument.

### Features

* migrate to eQuantic.Core.Data v5 ([e58b42d](https://github.com/eQuantic/core-api/commit/e58b42d35d9b9f5ab072cd60e1c7fef67da217f0))

## [2.1.0](https://github.com/eQuantic/core-api/compare/v2.0.0...v2.1.0) (2026-07-18)

### Features

* adopt the eQuantic.Linq family query collections ([213e5b7](https://github.com/eQuantic/core-api/commit/213e5b7818471e14310800ce3888c07cb7e51cc5))

## [2.0.0](https://github.com/eQuantic/core-api/compare/v1.9.3...v2.0.0) (2026-07-18)

### ⚠ BREAKING CHANGES

* .NET 6 and .NET 9 support is dropped (end of life).
Filtering and sorting now use the eQuantic.Linq v3 engine:
PagedListRequest<TEntity>.FilterBy/OrderBy bind filterBy/orderBy query
values into the new typed FilteringCollection<TEntity> (serializable
ExpressionModel items, AND-combined) and SortingCollection<TEntity>
(QuerySort items) — the eQuantic.Linq v2 IFiltering/ISorting types and the
eQuantic.Core.Mvc model binders are gone (binding works natively in MVC and
Minimal APIs via TryParse/BindAsync).
IWithReferenceId<TDataEntity, TKey>.GetReferenceFiltering() is replaced by
GetReferenceFilter() returning Expression<Func<TDataEntity, bool>>.
AddApiDocumentation now documents the v3 filter grammar and entity member
paths (eQuantic.Linq.Web.Swashbuckle + PagedListRequestOperationFilter,
Swashbuckle 10 on both targets); the ExpressionOperationFilter and
ExpressionSchemaFilter are removed.

### Features

* eQuantic.Core.Api v2 ([e38a871](https://github.com/eQuantic/core-api/commit/e38a8718797617ccf1f9084c5fc1adc00e680572))

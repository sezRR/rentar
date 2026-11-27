using Microsoft.Extensions.DependencyInjection;
using Rentar.Modules.Fleet.Application.Cars.Commands;
using Rentar.Modules.Fleet.Application.Cars.Queries;
using Rentar.Modules.Fleet.Application.Common.Models;
using Rentar.Modules.Identity.Application.Users.Queries;
using Rentar.Modules.Identity.Domain;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Application.Validation;
using Rentar.Shared.Infrastructure.UseCases;
using Rentar.Shared.Kernel.Paging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Rentar.Api.IntegrationTests;

/// <summary>
/// The decorators the host wraps a handler in, outermost first, as the handler's attributes ask: validation, then the
/// cache, then the transaction, so invalid input never reaches the cache or a transaction, and a cache is cleared only
/// once the change it tells about has committed.
/// </summary>
public class UseCasePipelineTests(RentarApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public void ATransactionalCommand_ThatChangesCachedAnswers_ClearsTheCacheOutsideItsTransaction()
    {
        Assert.Equal(
            [typeof(ValidatingCommandHandler<DeleteCarCommand>), typeof(CacheInvalidatingCommandHandler<DeleteCarCommand>),
                typeof(TransactionalCommandHandler<DeleteCarCommand>), typeof(DeleteCarCommandHandler)],
            ChainOf<ICommandHandler<DeleteCarCommand>>());
    }

    [Fact]
    public void ACachedQuery_IsValidatedBeforeTheCacheIsRead()
    {
        Assert.Equal(
            [typeof(ValidatingQueryHandler<GetCarsByBrandQuery, Page<CarDetailResponse>>),
                typeof(CachingQueryHandler<GetCarsByBrandQuery, Page<CarDetailResponse>>), typeof(GetCarsByBrandQueryHandler)],
            ChainOf<IQueryHandler<GetCarsByBrandQuery, Page<CarDetailResponse>>>());
    }

    [Fact]
    public void AHandlerWithoutAttributes_IsOnlyValidated()
    {
        Assert.Equal(
            [typeof(ValidatingQueryHandler<GetUsersQuery, Page<User>>), typeof(GetUsersQueryHandler)],
            ChainOf<IQueryHandler<GetUsersQuery, Page<User>>>());
    }

    /// <summary>The types from the resolved service down to the handler, each decorator followed into the one it wraps.</summary>
    private List<Type> ChainOf<TService>()
    {
        var chain = new List<Type>();
        object current = Factory.Services.GetRequiredService<TService>();

        while (current is not null)
        {
            chain.Add(current.GetType());
            current = current.GetType()
                .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                .Where(field => field.FieldType == typeof(TService))
                .Select(field => field.GetValue(current))
                .SingleOrDefault();
        }

        return chain;
    }
}

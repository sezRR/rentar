using Microsoft.Extensions.DependencyInjection;
using Rentar.Modules.Customers.Application.Commands;
using Rentar.Modules.Customers.Domain;
using Rentar.Modules.Fleet.Application.Cars.Commands;
using Rentar.Modules.Fleet.Application.Cars.Queries;
using Rentar.Modules.Fleet.Application.Common.Models;
using Rentar.Modules.Identity.Application.Users.Queries;
using Rentar.Modules.Identity.Domain;
using Rentar.Shared.Application.Behaviors;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Kernel.Paging;
using System.Reflection;
using Xunit;

namespace Rentar.Api.IntegrationTests;

/// <summary>
/// The behaviors the host wraps a handler in, outermost first: validation, then the cache when the use case opts into
/// it, then the transaction around every command. Invalid input never reaches the cache or a transaction, and a cache is
/// cleared only once the change it tells about has committed.
/// </summary>
public class UseCasePipelineTests(RentarApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public void ACommandThatChangesCachedAnswers_ClearsTheCacheOutsideItsTransaction()
    {
        Assert.Equal(
            [typeof(CommandValidationBehavior<DeleteCarCommand>), typeof(CommandCacheInvalidationBehavior<DeleteCarCommand>),
                typeof(CommandTransactionBehavior<DeleteCarCommand>), typeof(DeleteCarCommandHandler)],
            ChainOf<ICommandHandler<DeleteCarCommand>>());
    }

    [Fact]
    public void ACommandThatChangesNoCachedAnswers_IsValidatedAndRunInItsTransaction()
    {
        Assert.Equal(
            [typeof(CommandValidationBehavior<CreateCustomerCommand, Customer>),
                typeof(CommandTransactionBehavior<CreateCustomerCommand, Customer>), typeof(CreateCustomerCommandHandler)],
            ChainOf<ICommandHandler<CreateCustomerCommand, Customer>>());
    }

    [Fact]
    public void ACachedQuery_IsValidatedBeforeTheCacheIsRead()
    {
        Assert.Equal(
            [typeof(QueryValidationBehavior<GetCarsByBrandQuery, Page<CarDetailResponse>>),
                typeof(QueryCachingBehavior<GetCarsByBrandQuery, Page<CarDetailResponse>>), typeof(GetCarsByBrandQueryHandler)],
            ChainOf<IQueryHandler<GetCarsByBrandQuery, Page<CarDetailResponse>>>());
    }

    [Fact]
    public void AQueryThatIsNotCached_IsOnlyValidated()
    {
        Assert.Equal(
            [typeof(QueryValidationBehavior<GetUsersQuery, Page<User>>), typeof(GetUsersQueryHandler)],
            ChainOf<IQueryHandler<GetUsersQuery, Page<User>>>());
    }

    /// <summary>The types from the resolved service down to the handler, each behavior followed into the one it wraps.</summary>
    private List<Type> ChainOf<TService>() where TService : notnull
    {
        var chain = new List<Type>();
        using var scope = Factory.Services.CreateScope();
        object? current = scope.ServiceProvider.GetRequiredService<TService>();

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

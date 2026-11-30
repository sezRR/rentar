using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Rentar.Modules.Customers.Application.Commands;
using Rentar.Modules.Customers.Domain;
using Rentar.Modules.Fleet.Application.Brands.Commands;
using Rentar.Modules.Fleet.Application.Brands.Queries;
using Rentar.Modules.Fleet.Application.Cars.Commands;
using Rentar.Modules.Fleet.Application.Cars.Queries;
using Rentar.Modules.Fleet.Application.Common.Models;
using Rentar.Modules.Identity.Application.Users.Queries;
using Rentar.Modules.Identity.Domain;
using Rentar.Shared.Application.Behaviors;
using Rentar.Shared.Application.UseCases;
using Rentar.Shared.Infrastructure.Modules;
using Rentar.Shared.Kernel.Paging;
using Xunit;

namespace Rentar.Api.IntegrationTests;

/// <summary>
/// The behaviors the sender runs a handler in, outermost first: validation, then the cache when the use case opts into
/// it, then the transaction around every command. Invalid input never reaches the cache or a transaction, and a cache
/// is cleared only once the change it tells about has committed.
/// </summary>
public class UseCasePipelineTests(RentarApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public void ACommandThatChangesCachedAnswers_ClearsTheCacheOutsideItsTransaction()
    {
        Assert.Equal(
            [typeof(ValidationBehavior<DeleteCarCommand, Unit>), typeof(CacheInvalidationBehavior<DeleteCarCommand, Unit>),
                typeof(TransactionBehavior<DeleteCarCommand, Unit>), typeof(DeleteCarCommandHandler)],
            PipelineOf<ICommandHandler<DeleteCarCommand>, DeleteCarCommand, Unit>(UseCaseKind.Command));
    }

    [Fact]
    public void ACommandThatChangesNoCachedAnswers_IsValidatedAndRunInItsTransaction()
    {
        Assert.Equal(
            [typeof(ValidationBehavior<CreateCustomerCommand, Customer>),
                typeof(TransactionBehavior<CreateCustomerCommand, Customer>), typeof(CreateCustomerCommandHandler)],
            PipelineOf<ICommandHandler<CreateCustomerCommand, Customer>, CreateCustomerCommand, Customer>(UseCaseKind.Command));
    }

    [Fact]
    public void ACachedQuery_IsValidatedBeforeTheCacheIsRead()
    {
        Assert.Equal(
            [typeof(ValidationBehavior<GetCarsByBrandQuery, Page<CarDetailResponse>>),
                typeof(QueryCachingBehavior<GetCarsByBrandQuery, Page<CarDetailResponse>>), typeof(GetCarsByBrandQueryHandler)],
            PipelineOf<IQueryHandler<GetCarsByBrandQuery, Page<CarDetailResponse>>, GetCarsByBrandQuery, Page<CarDetailResponse>>(UseCaseKind.Query));
    }

    [Fact]
    public void AQueryThatIsNotCached_IsOnlyValidated()
    {
        Assert.Equal(
            [typeof(ValidationBehavior<GetUsersQuery, Page<User>>), typeof(GetUsersQueryHandler)],
            PipelineOf<IQueryHandler<GetUsersQuery, Page<User>>, GetUsersQuery, Page<User>>(UseCaseKind.Query));
    }

    [Fact]
    public async Task TheSender_RunsACommandWithAResult_ACommandWithout_AndAQuery()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scope = Factory.Services.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var brand = await sender.SendAsync(new CreateBrandCommand("Sent brand"), cancellationToken);
        await sender.SendAsync(new UpdateBrandCommand(brand.Id, "Renamed brand"), cancellationToken);
        var renamed = await sender.SendAsync(new GetBrandByIdQuery(brand.Id), cancellationToken);

        Assert.Equal("Renamed brand", renamed?.BrandName);
    }

    [Fact]
    public async Task TheSender_RunsTheHandlerInsideItsBehaviors()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        await Assert.ThrowsAsync<ValidationException>(() =>
            sender.SendAsync(new CreateBrandCommand(""), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task TheSender_RefusesAUseCaseWithNoHandler()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sender.SendAsync(new UnhandledQuery(), TestContext.Current.CancellationToken));
        Assert.Contains(nameof(UnhandledQuery), refusal.Message);
    }

    /// <summary>A query no module handles.</summary>
    private sealed record UnhandledQuery : IQuery<int>;

    [Fact]
    public async Task TheRegistrationList_RunsBehaviorsOutermostFirst_EachForTheKindsItWasAddedFor()
    {
        var services = new ServiceCollection();
        services.AddSingleton<PipelineLog>();
        services.AddScoped<ICommandHandler<LoggedCommand>, LoggedCommandHandler>();
        services.AddScoped<IQueryHandler<LoggedQuery, int>, LoggedQueryHandler>();
        services.AddUseCasePipeline(pipeline => pipeline
            .Add(typeof(OuterBehavior<,>))
            .AddForQueries(typeof(QueryBehavior<,>))
            .AddForCommands(typeof(CommandBehavior<,>))
            .Add(typeof(InnerBehavior<,>)));

        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        await using var scope = provider.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var log = provider.GetRequiredService<PipelineLog>();

        await sender.SendAsync(new LoggedCommand(), TestContext.Current.CancellationToken);
        Assert.Equal(["outer", "command", "inner", "handler"], log.Drain());

        Assert.Equal(42, await sender.SendAsync(new LoggedQuery(), TestContext.Current.CancellationToken));
        Assert.Equal(["outer", "query", "inner", "handler"], log.Drain());
    }

    [Theory]
    [InlineData(typeof(string))]
    [InlineData(typeof(OuterBehavior<LoggedQuery, int>))]
    [InlineData(typeof(LoggingBehavior<,>))]
    [InlineData(typeof(SwappedBehavior<,>))]
    public void TheRegistrationList_RefusesATypeThatIsNotAnOpenBehavior(Type type)
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentException>(() => services.AddUseCasePipeline(pipeline => pipeline.Add(type)));
    }

    [Fact]
    public void ThePipeline_RefusesToBeRegisteredTwice()
    {
        var services = new ServiceCollection();
        services.AddUseCasePipeline(pipeline => pipeline.Add(typeof(OuterBehavior<,>)));

        Assert.Throws<InvalidOperationException>(() => services.AddUseCasePipeline(pipeline => pipeline.Add(typeof(OuterBehavior<,>))));
    }

    private sealed record LoggedCommand : ICommand;

    private sealed record LoggedQuery : IQuery<int>;

    /// <summary>What ran, in order, across the behaviors and handlers of the registration test.</summary>
    private sealed class PipelineLog
    {
        private readonly List<string> _entries = [];

        public void Add(string entry) => _entries.Add(entry);

        public List<string> Drain()
        {
            var entries = _entries.ToList();
            _entries.Clear();
            return entries;
        }
    }

    private sealed class LoggedCommandHandler(PipelineLog log) : ICommandHandler<LoggedCommand>
    {
        public Task HandleAsync(LoggedCommand command, CancellationToken cancellationToken = default)
        {
            log.Add("handler");
            return Task.CompletedTask;
        }
    }

    private sealed class LoggedQueryHandler(PipelineLog log) : IQueryHandler<LoggedQuery, int>
    {
        public Task<int> HandleAsync(LoggedQuery query, CancellationToken cancellationToken = default)
        {
            log.Add("handler");
            return Task.FromResult(42);
        }
    }

    private abstract class LoggingBehavior<TUseCase, TResult>(PipelineLog log, string name) : IUseCaseBehavior<TUseCase, TResult>
    {
        public Task<TResult> HandleAsync(TUseCase useCase, UseCaseHandlerDelegate<TResult> next, CancellationToken cancellationToken)
        {
            log.Add(name);
            return next(cancellationToken);
        }
    }

    private sealed class OuterBehavior<TUseCase, TResult>(PipelineLog log) : LoggingBehavior<TUseCase, TResult>(log, "outer");

    private sealed class CommandBehavior<TUseCase, TResult>(PipelineLog log) : LoggingBehavior<TUseCase, TResult>(log, "command");

    private sealed class QueryBehavior<TUseCase, TResult>(PipelineLog log) : LoggingBehavior<TUseCase, TResult>(log, "query");

    private sealed class InnerBehavior<TUseCase, TResult>(PipelineLog log) : LoggingBehavior<TUseCase, TResult>(log, "inner");

    /// <summary>
    /// Takes its type parameters in the other order, so the container could not close it from a use case and result.
    /// </summary>
    private sealed class SwappedBehavior<TResult, TUseCase>(PipelineLog log) : LoggingBehavior<TUseCase, TResult>(log, "swapped");

    /// <summary>
    /// The behaviors the sender runs a use case of <paramref name="kind"/> in, outermost first, followed by what its
    /// handler resolves to: the handler class itself, with nothing wrapped around it.
    /// </summary>
    private List<Type> PipelineOf<THandler, TUseCase, TResult>(UseCaseKind kind) where THandler : notnull
    {
        using var scope = Factory.Services.CreateScope();
        var behaviors = scope.ServiceProvider.GetKeyedServices<IUseCaseBehavior<TUseCase, TResult>>(kind);

        return [.. behaviors.Select(behavior => behavior.GetType()), scope.ServiceProvider.GetRequiredService<THandler>().GetType()];
    }
}

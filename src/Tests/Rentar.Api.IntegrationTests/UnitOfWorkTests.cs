using Microsoft.Extensions.DependencyInjection;
using Rentar.Modules.Customers.Application.Commands;
using Rentar.Modules.Customers.Contracts.Events;
using Rentar.Modules.Fleet.Application.Brands.Commands;
using Rentar.Modules.Fleet.Application.Common.Interfaces;
using Rentar.Modules.Fleet.Domain;
using Rentar.Modules.Fleet.Infrastructure.Persistence;
using Rentar.Shared.Application.Data;
using Rentar.Shared.Application.Events;
using Xunit;

namespace Rentar.Api.IntegrationTests;

/// <summary>
/// A module's unit of work against the real database: its transaction holds the repositories' writes, and its callbacks
/// run once that transaction has ended, in the order they were registered.
/// </summary>
public class UnitOfWorkTests(RentarApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task Commit_KeepsTheWrites_AndRunsTheCommittedCallbacksInOrder()
    {
        var ran = new List<string>();

        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var unitOfWork = UnitOfWorkOf(scope);
            await unitOfWork.BeginTransactionAsync(TestContext.Current.CancellationToken);

            await BrandsOf(scope).AddAsync(new Brand("Committed"), TestContext.Current.CancellationToken);
            unitOfWork.OnCommitted(() => Record(ran, "first"));
            unitOfWork.OnCommitted(() => Record(ran, "second"));
            unitOfWork.OnRolledBack(() => Record(ran, "rolled back"));

            await unitOfWork.CommitAsync(TestContext.Current.CancellationToken);

            Assert.False(unitOfWork.HasActiveTransaction);
        }

        Assert.Equal(["first", "second"], ran);
        Assert.Equal(1, await CountBrandsAsync("Committed"));
    }

    [Fact]
    public async Task Rollback_DiscardsTheWrites_ForgetsWhatWasTracked_AndRunsTheRolledBackCallbacks()
    {
        var ran = new List<string>();

        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var unitOfWork = UnitOfWorkOf(scope);
            var context = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
            await unitOfWork.BeginTransactionAsync(TestContext.Current.CancellationToken);

            await BrandsOf(scope).AddAsync(new Brand("Written"), TestContext.Current.CancellationToken);
            context.Add(new Brand("Tracked"));
            unitOfWork.OnCommitted(() => Record(ran, "committed"));
            unitOfWork.OnRolledBack(() => Record(ran, "rolled back"));

            await unitOfWork.RollbackAsync();

            Assert.False(unitOfWork.HasActiveTransaction);
            Assert.Empty(context.ChangeTracker.Entries());
        }

        Assert.Equal(["rolled back"], ran);
        Assert.Equal(0, await CountBrandsAsync("Written"));
    }

    [Fact]
    public async Task ACallbackThatThrows_IsSkipped_AndTheNextOneStillRuns()
    {
        var ran = new List<string>();

        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var unitOfWork = UnitOfWorkOf(scope);
            await unitOfWork.BeginTransactionAsync(TestContext.Current.CancellationToken);

            unitOfWork.OnCommitted(() => throw new InvalidOperationException("The file could not be deleted."));
            unitOfWork.OnCommitted(() => Record(ran, "after the failure"));

            await unitOfWork.CommitAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(["after the failure"], ran);
    }

    [Fact]
    public async Task AScopeThatEndsWithTheTransactionOpen_RollsItBack()
    {
        var ran = new List<string>();

        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var unitOfWork = UnitOfWorkOf(scope);
            await unitOfWork.BeginTransactionAsync(TestContext.Current.CancellationToken);

            await BrandsOf(scope).AddAsync(new Brand("Abandoned"), TestContext.Current.CancellationToken);
            unitOfWork.OnRolledBack(() => Record(ran, "rolled back"));
        }

        Assert.Equal(["rolled back"], ran);
        Assert.Equal(0, await CountBrandsAsync("Abandoned"));
    }

    [Fact]
    public async Task OutsideATransaction_NoCallbackCanBeRegistered_AndNoneCanBeBegunTwice()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var unitOfWork = UnitOfWorkOf(scope);

        Assert.Throws<InvalidOperationException>(() => unitOfWork.OnCommitted(() => Task.CompletedTask));
        Assert.Throws<InvalidOperationException>(() => unitOfWork.OnRolledBack(() => Task.CompletedTask));
        await Assert.ThrowsAsync<InvalidOperationException>(() => unitOfWork.CommitAsync(TestContext.Current.CancellationToken));

        await unitOfWork.BeginTransactionAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<InvalidOperationException>(() => unitOfWork.BeginTransactionAsync(TestContext.Current.CancellationToken));
        await unitOfWork.RollbackAsync();
    }

    [Fact]
    public async Task AnEventPublished_IsKeptOnlyWhenItsTransactionCommits_AndNeedsOne()
    {
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWorkResolver>().For(typeof(CreateCustomerCommand));
            var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                publisher.PublishAsync(new CustomerCreatedEvent(1, 1, null), TestContext.Current.CancellationToken));

            await unitOfWork.BeginTransactionAsync(TestContext.Current.CancellationToken);
            await publisher.PublishAsync(new CustomerCreatedEvent(1, 1, null), TestContext.Current.CancellationToken);
            await unitOfWork.RollbackAsync();

            await unitOfWork.BeginTransactionAsync(TestContext.Current.CancellationToken);
            await publisher.PublishAsync(new CustomerCreatedEvent(2, 2, null), TestContext.Current.CancellationToken);
            await unitOfWork.CommitAsync(TestContext.Current.CancellationToken);
        }

        Assert.Single(await Factory.OutboxAsync("customers"));
    }

    [Fact]
    public async Task AUseCase_FindsTheUnitOfWorkOfItsOwnModule()
    {
        await using var scope = Factory.Services.CreateAsyncScope();

        Assert.Same(
            scope.ServiceProvider.GetRequiredService<Rentar.Shared.Infrastructure.Persistence.ModuleUnitOfWork<FleetDbContext>>(),
            UnitOfWorkOf(scope));
        Assert.Throws<InvalidOperationException>(() =>
            scope.ServiceProvider.GetRequiredService<IUnitOfWorkResolver>().For(typeof(UnitOfWorkTests)));
    }

    private static IUnitOfWork UnitOfWorkOf(AsyncServiceScope scope)
    {
        return scope.ServiceProvider.GetRequiredService<IUnitOfWorkResolver>().For(typeof(CreateBrandCommand));
    }

    private static IBrandRepository BrandsOf(AsyncServiceScope scope)
    {
        return scope.ServiceProvider.GetRequiredService<IBrandRepository>();
    }

    private Task<long> CountBrandsAsync(string name)
    {
        return Factory.CountAsync($"""SELECT count(*) FROM fleet."Brands" WHERE "BrandName" = '{name}'""");
    }

    private static Task Record(List<string> ran, string callback)
    {
        ran.Add(callback);
        return Task.CompletedTask;
    }
}

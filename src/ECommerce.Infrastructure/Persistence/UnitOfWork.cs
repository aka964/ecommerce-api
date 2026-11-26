using ECommerce.Application.Abstractions;
using ECommerce.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Wolverine.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Persistence;

/// <summary>
/// Saves the aggregates and their domain events in one database transaction (Wolverine's
/// EF Core outbox). The events are sent to RabbitMQ only after the commit succeeds, so a
/// listener never sees an event for a change that was rolled back, and no event is lost.
/// </summary>
internal sealed class UnitOfWork(IDbContextOutbox<AppDbContext> outbox) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        var aggregates = outbox.DbContext.ChangeTracker
            .Entries<IHasDomainEvents>()
            .Select(entry => entry.Entity)
            .Where(aggregate => aggregate.DomainEvents.Count > 0)
            .ToList();

        foreach (var aggregate in aggregates)
        {
            foreach (var domainEvent in aggregate.DomainEvents)
                await outbox.PublishAsync(domainEvent);
            aggregate.ClearDomainEvents();
        }

        try
        {
            await outbox.SaveChangesAndFlushMessagesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException("The data was changed by another request.", ex);
        }
    }
}

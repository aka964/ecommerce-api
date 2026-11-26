namespace ECommerce.Domain.Common;

public interface IDomainEvent;

public abstract class Entity<TId>
    where TId : struct
{
    public TId Id { get; protected init; }
}

/// <summary>
/// Consistency boundary. Everything inside an aggregate changes through its methods,
/// so its rules hold after every operation. It records what happened as domain events.
/// </summary>
public abstract class AggregateRoot<TId> : Entity<TId>, IHasDomainEvents
    where TId : struct
{
    private readonly List<IDomainEvent> _domainEvents = [];

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents;

    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();
}

public interface IHasDomainEvents
{
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }
    void ClearDomainEvents();
}

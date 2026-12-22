namespace Askesis.SharedKernel;

/// <summary>Reacts to a domain event published by another module.</summary>
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}

namespace Askesis.SharedKernel;

/// <summary>Delivers a domain event to its handlers within the process.</summary>
public interface IDomainEventDispatcher
{
    Task DispatchAsync<TEvent>(TEvent domainEvent, CancellationToken cancellationToken)
        where TEvent : IDomainEvent;
}

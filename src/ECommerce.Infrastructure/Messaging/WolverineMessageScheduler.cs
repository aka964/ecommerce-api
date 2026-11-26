using ECommerce.Application.Abstractions;
using Wolverine;

namespace ECommerce.Infrastructure.Messaging;

/// <summary>Durable delayed messages, stored in PostgreSQL by Wolverine until they are due.</summary>
internal sealed class WolverineMessageScheduler(IMessageBus bus) : IMessageScheduler
{
    public async Task ScheduleAsync(object message, TimeSpan delay, CancellationToken cancellationToken) =>
        await bus.ScheduleAsync(message, delay);
}

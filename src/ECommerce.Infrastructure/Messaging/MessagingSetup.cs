using ECommerce.Application.Messaging;
using ECommerce.Domain.Common;
using JasperFx.Core;
using Microsoft.Extensions.Configuration;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.ErrorHandling;
using Wolverine.Postgresql;
using Wolverine.RabbitMQ;

namespace ECommerce.Infrastructure.Messaging;

public static class MessagingSetup
{
    public const string EventsQueue = "ecommerce-events";

    /// <summary>
    /// Domain events and scheduled messages go through a durable outbox in PostgreSQL, then
    /// RabbitMQ. The listener uses a durable inbox, so each message is handled once even if
    /// RabbitMQ delivers it twice.
    /// </summary>
    public static void ConfigureMessaging(this WolverineOptions options, IConfiguration configuration)
    {
        var database = configuration.GetConnectionString("Database")
            ?? throw new InvalidOperationException("ConnectionStrings:Database is not set.");
        var rabbitMq = configuration.GetConnectionString("RabbitMq")
            ?? throw new InvalidOperationException("ConnectionStrings:RabbitMq is not set.");

        // Only the listeners below handle messages. Mediator handles commands and queries.
        options.Discovery.DisableConventionalDiscovery();
        foreach (var listener in Listeners.All)
            options.Discovery.IncludeType(listener);

        options.PersistMessagesWithPostgresql(database, "wolverine");
        options.UseEntityFrameworkCoreTransactions();

        options.UseRabbitMq(new Uri(rabbitMq)).AutoProvision();
        options.PublishMessage<ExpireUnpaidOrder>().ToRabbitQueue(EventsQueue);
        options.Publish(rule =>
        {
            rule.MessagesImplementing<IDomainEvent>();
            rule.ToRabbitQueue(EventsQueue);
        });
        options.ListenToRabbitQueue(EventsQueue).UseDurableInbox();
        options.Policies.UseDurableOutboxOnAllSendingEndpoints();

        // Transient failures (SMTP down, deadlock) are retried; after that the message is
        // parked in the dead-letter table for inspection instead of being lost.
        options.Policies.OnAnyException()
            .RetryWithCooldown(1.Seconds(), 5.Seconds(), 30.Seconds())
            .Then.MoveToErrorQueue();
    }
}

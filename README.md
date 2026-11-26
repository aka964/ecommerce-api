# ECommerce API

A clothing store backend built to show how I structure a .NET service: a rich domain model, CQRS through a mediator pipeline, a transactional outbox for events, and tests at every layer.

**Stack:** .NET 10, ASP.NET Core minimal APIs, Mediator (source generated), FluentValidation, EF Core 10 + PostgreSQL, Wolverine (outbox, scheduled messages, RabbitMQ), JWT with rotating refresh tokens, Stripe Checkout, xUnit + FakeItEasy + FluentAssertions + Testcontainers.

## Architecture

```mermaid
flowchart LR
    Client -->|HTTP| Api
    subgraph Api[ECommerce.Api]
        Endpoints[Minimal API endpoints]
    end
    subgraph App[ECommerce.Application]
        Pipeline[Logging → Authorization → Validation]
        Handlers[Command and query handlers]
        Listeners[Domain event listeners]
    end
    subgraph Domain[ECommerce.Domain]
        Aggregates[Product · Cart · Order · User]
    end
    subgraph Infra[ECommerce.Infrastructure]
        Ef[EF Core + PostgreSQL]
        Outbox[Wolverine outbox]
        Stripe[Stripe gateway]
        Smtp[SMTP]
    end
    Endpoints --> Pipeline --> Handlers --> Aggregates
    Handlers --> Ef
    Ef -- same transaction --> Outbox
    Outbox --> RabbitMQ[(RabbitMQ)] --> Listeners
    Listeners --> Smtp
    Handlers --> Stripe
    Stripe -. webhook .-> Endpoints
```

Dependencies point inward. The domain project references nothing; the application layer depends only on abstractions it owns (`IUnitOfWork`, repositories, `IPaymentGateway`, `IEmailSender`).

## Domain model

Each aggregate owns its rules and is only changed through its own methods. Setters are private, factories return a `Result`, and broken invariants never reach the database.

| Aggregate | What it guarantees |
|---|---|
| `Product` | Variants with unique SKUs, stock never below zero, discount at most 90%, cannot be published without a variant, archived products cannot be sold |
| `Cart` | One line per variant, at most 10 of one item and 50 lines |
| `Order` | Prices and address frozen at checkout, a strict lifecycle, idempotent payment, stock released exactly once on cancel |
| `User` | Normalised unique email, lockout after 5 failed logins, refresh token rotation with reuse detection, its own address book |

Aggregates reference each other by strongly typed ids (`ProductId`, `OrderId` and so on), never by navigation properties. Concurrency is handled with PostgreSQL `xmin` row versions, so two customers buying the last item cannot both succeed.

### Order lifecycle

```mermaid
stateDiagram-v2
    [*] --> PendingPayment: Place
    PendingPayment --> Paid: payment webhook
    PendingPayment --> Cancelled: customer, admin, or 30 min timeout
    Paid --> Shipped: admin
    Paid --> Cancelled: admin
    Shipped --> Delivered: admin
    Cancelled --> [*]: stock released
    Delivered --> [*]
```

## How a request flows

1. An endpoint maps the HTTP request to a command and sends it through `ISender`.
2. The pipeline logs the outcome, rejects admin-only messages from non-admins (a second gate behind the endpoint policy), and runs validators.
3. The handler loads aggregates, calls their methods, and commits through `IUnitOfWork`.
4. The unit of work collects the domain events raised during the call and stores them in the Wolverine outbox **in the same transaction** as the data. Events are never lost and never sent for a rolled back change.
5. Listeners react asynchronously: confirmation emails, releasing stock of cancelled orders, and expiring unpaid orders after 30 minutes via a scheduled message.

Errors are values, not exceptions. Every `Error` has a type that maps to one status code and is returned as RFC 9457 problem details.

## Security

- Access tokens last 15 minutes. Refresh tokens are random, stored only as SHA-256 hashes, rotate on every use, and reusing an old one revokes the whole family.
- Unknown emails and wrong passwords take the same time and return the same error.
- Admin endpoints are protected twice: an authorization policy on the route and `IAdminOnly` in the pipeline. A test fails if a catalog command is added without the marker.
- Customers only ever see their own orders and addresses; someone else's id returns 404.
- Login and registration are rate limited. The Stripe webhook is verified by signature.
- No secrets are committed. Local values live in user secrets or `docker-compose.yml` defaults.

## Running it

Requirements: .NET 10 SDK and Docker.

```bash
docker compose up -d                 # PostgreSQL, RabbitMQ, Mailpit
cd src/ECommerce.Api
dotnet user-secrets set "Jwt:SigningKey" "$(openssl rand -base64 48)"
dotnet user-secrets set "Seed:AdminPassword" "choose-a-password"
dotnet run
```

In Development the API applies migrations, seeds the admin (`admin@example.test`), uses a fake payment gateway, and serves the API reference at `/scalar`. Emails show up in Mailpit at http://localhost:8025.

To use real Stripe test mode, set `Stripe:SecretKey` and `Stripe:WebhookSecret` in user secrets and forward webhooks with `stripe listen --forward-to localhost:5000/api/payments/webhook`.

Or run everything in containers: `docker compose --profile api up --build`.

## Tests

```bash
dotnet test
```

| Project | What it covers |
|---|---|
| `ECommerce.Domain.Tests` | Aggregate invariants and state transitions, no mocks |
| `ECommerce.Application.Tests` | Handlers and pipeline behaviours with fakes: success, validation, denied, not found, concurrency |
| `ECommerce.Api.IntegrationTests` | The real API against PostgreSQL and RabbitMQ in Testcontainers, end to end from registration to checkout |

## Project layout

```
src/
  ECommerce.Domain          aggregates, value objects, domain events, errors
  ECommerce.Application     commands, queries, validators, handlers, listeners
  ECommerce.Infrastructure  EF Core, Wolverine, Stripe, SMTP, JWT
  ECommerce.Api             endpoints, auth, problem details, composition root
tests/
```

## License

MIT

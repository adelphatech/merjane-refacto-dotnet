### Consignes .NET: 
* Ignorez les migrations BDD
* Ne pas modifier les classes qui ont un commentaire: `// WARN: Should not be changed during the exercise
`
* Pour lancer les tests: `dotnet test`

## Running the tests

Requires the .NET 7 SDK or newer, plus the .NET 7 and ASP.NET Core 7 runtimes.

```bash
dotnet test
```

The suite has 41 tests:

| Folder | What it covers |
|---|---|
| `Refacto.Dotnet.Controllers.Tests/Controllers/` | `POST /orders/{id}/processOrder` over HTTP, one test per business rule. These were written first, against the original code, and pass unchanged on every refactoring commit: they are the regression proof. |
| `Refacto.Dotnet.Controllers.Tests/Services/` | Unit tests for the order service and for each product handler. The handler tests use a fixed clock to check exact date boundaries. |

## Structure

| Layer | Class | Responsibility |
|---|---|---|
| HTTP | `OrdersController` | Calls the service and returns `{ "id": … }` |
| Application | `OrderProcessingService` | Loads the order, sends each product to its type's handler, saves after each product |
| Business rules | `NormalProductHandler`, `SeasonalProductHandler`, `ExpirableProductHandler` | Every rule for one product type, in one file |
| Data access | `OrderRepository` | EF Core queries and saves |
| Cross-cutting | `IDateTimeProvider`, `INotificationService` | Current time (injectable for tests), notifications (unchanged) |

## Known issues, kept on purpose

The exercise asks for no regression compared with the existing code, so these behaviours of the original code are kept. Each one is locked in by a test whose name ends in `_KnownIssue`:

1. An EXPIRABLE product that is out of stock but not expired gets an expiration notification and is set to 0.
2. A SEASONAL product ordered before its season starts gets an out-of-stock notification.
3. A NORMAL product that is out of stock with a lead time of 0 triggers no notification.
4. A product with an unknown or missing type is skipped without any notification.
5. A SEASONAL product is not "in season" on the first or last day of its season.
6. An unknown order ID returns 500, not 404.
7. An EXPIRABLE product with no expiry date makes the request fail with 500. Products processed before it keep their changes.

The reasoning behind these decisions is in [`intent/`](intent/): `intent.md` (what was asked), `spec.md` (the rules, as testable requirements) and `plan.md` (the order of work).

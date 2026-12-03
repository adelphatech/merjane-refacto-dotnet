# merjane-refacto-dotnet — Codebase Documentation

> **This document describes the original code, at baseline commit `389b304`.** The refactored structure and the known issues kept on purpose are summarised in the [README](README.md). The decisions are in [`intent/`](intent/).

## 1. What this repository is

A small ASP.NET Core Web API built as a **refactoring exercise**. The code works, but it is deliberately hard to maintain. The task is to improve its structure without changing what it does.

The original [README.md](README.md) (in French) gives the exercise rules:

| Rule (original) | Meaning |
|---|---|
| *Ignorez les migrations BDD* | Ignore database migrations: the app uses an in-memory database. |
| *Ne pas modifier les classes qui ont un commentaire `// WARN: Should not be changed during the exercise`* | Do not modify classes that carry this comment (listed in [§7](#7-frozen-files-do-not-modify)). |
| *Pour lancer les tests : `dotnet test`* | Run the tests with `dotnet test`. |

The domain: an **order** contains **products**. Processing an order takes one unit of each product out of stock. When a product cannot be supplied, a notification goes out. The rules for this depend on the product type: `NORMAL`, `SEASONAL` or `EXPIRABLE`.

---

## 2. Tech stack

| Concern | Technology | Version |
|---|---|---|
| Runtime / framework | .NET / ASP.NET Core (controllers) | `net7.0` |
| ORM | Entity Framework Core | 7.0.10 |
| Database | EF Core **InMemory** provider | 7.0.10 |
| API docs | Swashbuckle (Swagger UI) | 6.4.0 |
| Test framework | xUnit | 2.4.2 |
| Mocking | Moq + Moq.EntityFrameworkCore | 4.20.2 / 7.0.0.2 |
| Integration testing | Microsoft.AspNetCore.Mvc.Testing (`WebApplicationFactory`) | 7.0.10 |
| Coverage | coverlet.collector | 3.1.2 |

> ⚠️ .NET 7 reached end of support in May 2024. See [§8](#8-building-running-and-testing) for what that means on a machine without the .NET 7 runtime.

---

## 3. Repository layout

```
merjane-refacto-dotnet/
├── Refacto.DotNet.Controllers.sln             # Solution (2 projects)
├── README.md                                  # Exercise rules (French)
├── Refacto.DotNet.Controllers/                # Web API project
│   ├── Program.cs                             # Composition root: DI, EF, Swagger, pipeline
│   ├── Controllers/MyController.cs            # OrdersController (file name ≠ class name)
│   ├── Services/
│   │   ├── INotificationService.cs            # 🔒 frozen
│   │   └── Impl/
│   │       ├── NotificationService.cs         # 🔒 frozen (no-op implementation)
│   │       └── ProductService.cs              # Stock-shortage handling
│   ├── Entities/
│   │   ├── Order.cs                           # Order ⟷ Products (many-to-many)
│   │   └── Product.cs                         # Stock, type, dates
│   ├── Database/Context/AppDbContext.cs       # EF Core DbContext
│   ├── Dtos/Product/ProcessOrderResponse.cs   # Response record
│   ├── appsettings*.json                      # Logging only
│   └── Properties/launchSettings.json         # Local ports
└── Refacto.Dotnet.Controllers.Tests/          # xUnit test project
    ├── Controllers/
    │   ├── MyControllerIntegrationTests.cs    # End-to-end HTTP test
    │   └── SequentialCollectionDefinition.cs  # 🔒 frozen (disables test parallelism)
    ├── Services/MyUnitTests.cs                # ProductService unit test
    └── Usings.cs                              # global using Xunit
```

---

## 4. Architecture

```
HTTP POST /orders/{orderId}/processOrder
        │
        ▼
┌──────────────────────┐   uses   ┌──────────────────────┐   uses   ┌────────────────────────┐
│   OrdersController   │─────────▶│    ProductService    │─────────▶│  INotificationService  │
│ (holds most business │          │ (shortage handling)  │          │  (NotificationService: │
│        rules)        │          └──────────┬───────────┘          │   empty stubs)         │
└──────────┬───────────┘                     │                      └────────────────────────┘
           │            reads / writes       │
           └──────────────┬──────────────────┘
                          ▼
                ┌───────────────────┐
                │   AppDbContext    │──▶ EF Core InMemory DB "InMemoryDb"
                └───────────────────┘
```

### Dependency injection ([Program.cs](Refacto.DotNet.Controllers/Program.cs))

| Service | Lifetime | Notes |
|---|---|---|
| `ProductService` | Scoped | Registered as a **concrete class**, with no interface. |
| `INotificationService` → `NotificationService` | Scoped | |
| `AppDbContext` | Scoped (EF default) | `UseInMemoryDatabase("InMemoryDb")` |

The HTTP pipeline turns on Swagger in Development only, then registers HTTPS redirection, authorization (no auth scheme is configured) and controller routing.

The DI setup has two consequences that matter during the refactoring:
- Both the controller and `ProductService` take an `AppDbContext`. Within one request they get the **same scoped instance**, so they share a single change tracker.
- No endpoint creates orders and no seed data exists. When you start the app, its database is **empty**.

---

## 5. Data model

### `Product` → table `products` ([Product.cs](Refacto.DotNet.Controllers/Entities/Product.cs))

| Property | Column | Type | Meaning |
|---|---|---|---|
| `Id` | `id` | `long` (identity) | |
| `Name` | `name` | `string?` | Used in notifications |
| `Type` | `type` | `string?` | `"NORMAL"`, `"SEASONAL"`, `"EXPIRABLE"` (magic strings, no enum) |
| `Available` | `available` | `int` | Units in stock |
| `LeadTime` | `lead_time` | `int` | Days needed to restock |
| `ExpiryDate` | `expiry_date` | `DateTime?` | Used by `EXPIRABLE` only |
| `SeasonStartDate` | `season_start_date` | `DateTime?` | Used by `SEASONAL` only |
| `SeasonEndDate` | `season_end_date` | `DateTime?` | Used by `SEASONAL` only |

### `Order` → table `orders` ([Order.cs](Refacto.DotNet.Controllers/Entities/Order.cs))

| Property | Type | Meaning |
|---|---|---|
| `Id` | `long` (identity) | |
| `Items` | `ICollection<Product>?` | The products in the order |

[AppDbContext.cs](Refacto.DotNet.Controllers/Database/Context/AppDbContext.cs) sets up a **unidirectional many-to-many** relation between orders and products (`HasMany(o => o.Items).WithMany()`). EF creates the join table itself. Each order item is a whole `Product` row, and there is **no quantity field**: every product in an order uses exactly one unit of stock.

---

## 6. API and business rules

### Endpoint

| | |
|---|---|
| **Method / route** | `POST /orders/{orderId}/processOrder` |
| **Path parameter** | `orderId` (`long`) |
| **Request body** | none |
| **Success** | `200 OK` with `{ "id": <orderId> }` ([ProcessOrderResponse](Refacto.DotNet.Controllers/Dtos/Product/ProcessOrderResponse.cs)) |
| **Unknown order** | `500 Internal Server Error`: the code throws a `NullReferenceException` because there is no null check |

### Processing algorithm

[MyController.cs:24-80](Refacto.DotNet.Controllers/Controllers/MyController.cs#L24-L80) loads the order with its `Items` and loops over each product. Each change is saved as soon as it is made.

#### `NORMAL`

| Condition | Effect |
|---|---|
| `Available > 0` | `Available -= 1`, save |
| `Available == 0` and `LeadTime > 0` | `ProductService.NotifyDelay` → **delay notification** (`leadTime`, `name`) |
| `Available == 0` and `LeadTime == 0` | Nothing happens; the case is skipped without any notification |

#### `SEASONAL`

"In season" means `today > SeasonStartDate && today < SeasonEndDate`, with **strict** comparisons and `today = DateTime.Now.Date`. A product is therefore *not* in season on its start date or its end date.

| Condition | Effect |
|---|---|
| In season and `Available > 0` | `Available -= 1`, save |
| Otherwise → [`HandleSeasonalProduct`](Refacto.DotNet.Controllers/Services/Impl/ProductService.cs#L24-L41): | |
| ↳ `now + LeadTime > SeasonEndDate` (a restock would arrive after the season ends) | **Out-of-stock notification**, `Available = 0`, save |
| ↳ `SeasonStartDate > now` (season has not started yet) | **Out-of-stock notification**, stock unchanged |
| ↳ otherwise (in season, out of stock, a restock arrives in time) | **Delay notification** |

#### `EXPIRABLE`

| Condition | Effect |
|---|---|
| `Available > 0` and `ExpiryDate > today` | `Available -= 1`, save |
| Otherwise → [`HandleExpiredProduct`](Refacto.DotNet.Controllers/Services/Impl/ProductService.cs#L43-L56): | |
| ↳ `Available > 0 && ExpiryDate > now` | `Available -= 1`. **Unreachable from the controller**: `ExpiryDate > now` implies `ExpiryDate > today`, so the controller would already have handled this case. |
| ↳ otherwise | **Expiration notification**, `Available = 0`, save. This also runs for products that are only *out of stock* and not expired. |

#### Any other `Type` (including `null`)

The product is ignored without any notification.

### Worked example (the integration test's data set)

The table traces what happens to the products seeded in [MyControllerIntegrationTests.cs:77-88](Refacto.Dotnet.Controllers.Tests/Controllers/MyControllerIntegrationTests.cs#L77-L88):

| Product | Type | Before | Rule applied | After | Notification |
|---|---|---|---|---|---|
| USB Cable | NORMAL | 30 | in stock | 29 | — |
| USB Dongle | NORMAL | 0, lead 10 | out of stock, lead > 0 | 0 | Delay (10) |
| Butter | EXPIRABLE | 30, expires +26 d | in stock, not expired | 29 | — |
| Milk | EXPIRABLE | 6, expired −2 d | expired | 0 | Expiration |
| Watermelon | SEASONAL | 30, season −2 d → +58 d | in season | 29 | — |
| Grapes | SEASONAL | 30, season +180 d → +240 d | not started | 30 | Out of stock |

> The integration test only checks that the response is successful and that the order exists. None of the outcomes in this table are asserted.

### Notifications

[`NotificationService`](Refacto.DotNet.Controllers/Services/Impl/NotificationService.cs) is an empty stub with three methods:

| Method | Called when |
|---|---|
| `SendDelayNotification(int leadTime, string productName)` | Stock will be replenished after `leadTime` days |
| `SendOutOfStockNotification(string productName)` | A seasonal product cannot be supplied |
| `SendExpirationNotification(string productName, DateTime expiryDate)` | An expirable product is expired (or is out of stock, see above) |

In tests, these calls are checked with a Moq mock of `INotificationService`.

---

## 7. Frozen files (do not modify)

These files carry `// WARN: Should not be changed during the exercise`:

- [Services/INotificationService.cs](Refacto.DotNet.Controllers/Services/INotificationService.cs)
- [Services/Impl/NotificationService.cs](Refacto.DotNet.Controllers/Services/Impl/NotificationService.cs)
- [Tests/Controllers/SequentialCollectionDefinition.cs](Refacto.Dotnet.Controllers.Tests/Controllers/SequentialCollectionDefinition.cs)

The notification contract is therefore fixed. A refactoring has to keep calling these methods with the same arguments.

---

## 8. Building, running and testing

### Prerequisites

You need the **.NET 7 SDK** (or a newer SDK) **plus the .NET 7 ASP.NET Core runtime**.

### Commands (from `merjane-refacto-dotnet/`)

```bash
dotnet build                                          # build both projects
dotnet test                                           # run the xUnit suite
dotnet run --project Refacto.DotNet.Controllers       # start the API
```

With the default `http` profile, the API listens on `http://localhost:5122`, and Swagger UI is at `http://localhost:5122/swagger` (Development only). The `https` profile adds `https://localhost:7035`.

> Because the in-memory database starts empty, every manual call to `processOrder` returns **500**: no order exists, and the null order is dereferenced. To try the endpoint by hand, add seed data or go through the integration test.

### Test suite

| Test | Type | What it checks |
|---|---|---|
| `MyUnitTests.Test` | Unit | `ProductService.NotifyDelay` calls `SaveChanges` once and sends one delay notification. The `AppDbContext` is mocked. |
| `MyControllerIntegrationTests.ProcessOrderShouldReturn` | Integration | It seeds 6 products and 1 order in an isolated in-memory DB, calls the endpoint through `WebApplicationFactory<Program>`, and expects 2xx. |

The integration test swaps the DB for `InMemoryDbForTesting-<type>` and registers a mocked `INotificationService`. It belongs to the `"Sequential"` collection so that it does not run in parallel with other tests that share the in-memory store.

### Verified results (on a machine with only the .NET 8/10 runtimes)

| Setup | Result |
|---|---|
| `dotnet build` (SDK 10) | ✅ Builds, with 7 nullable warnings in production code on a clean build |
| `dotnet test` as-is | ❌ Aborted: *"You must install or update .NET"* (the net7.0 runtime is missing) |
| `DOTNET_ROLL_FORWARD=Major dotnet test` | ⚠️ Unit test passes. The integration test fails with a 500 caused by an incompatibility between the v7 `TestServer` and the newer System.Text.Json (`PipeWriter.UnflushedBytes`). The failure is environmental, not a bug in the code. |
| Scratch copy retargeted to `net10.0` (EF/Mvc.Testing 10.0.0, Swashbuckle 10.0.1, Moq 4.20.70, Moq.EFCore 9.0.0.10) | ✅ 2/2 tests pass |

**Fix:** install the .NET 7 runtime, or retarget both projects to a supported TFM and update the packages as in the last row.

---

## 9. Code-quality issues (refactoring targets)

These are observations about the current code. They are not changes that have been made.

### Correctness / robustness
1. **No 404 for an unknown order.** A `null` order, or `null` `Items`, throws a `NullReferenceException` and the API returns 500 ([MyController.cs:31](Refacto.DotNet.Controllers/Controllers/MyController.cs#L31)).
2. **`(DateTime)p.ExpiryDate`** throws when an `EXPIRABLE` product has no expiry date ([ProductService.cs:52](Refacto.DotNet.Controllers/Services/Impl/ProductService.cs#L52)).
3. **Wrong notification:** an expirable product that is out of stock but not expired gets an *expiration* notification.
4. **Silent cases:** a `NORMAL` product with `LeadTime == 0`, or a product of unknown type, produces no outcome at all.
5. **Inconsistent "now":** the code mixes `DateTime.Now` and `DateTime.Now.Date`, and uses strict comparisons that leave out the season's start and end days.
6. **No atomicity:** `SaveChanges()` runs once per product. If the request fails partway through, the order is left partially processed.

### Design
7. **Business logic sits in the controller.** The type-specific rules are split between `OrdersController` and `ProductService`.
8. **Type checks rely on magic strings** (`"NORMAL"`, …), not an enum or polymorphic strategies.
9. **The controller depends on the concrete `ProductService`** and has no interface, which makes the controller hard to unit test.
10. **`DateTime.Now` is called directly,** so time-dependent rules cannot be tested deterministically (no clock abstraction such as `TimeProvider`).
11. **`NotifyDelay(leadTime, p)` sets `p.LeadTime = leadTime`,** which assigns the product's own value back to itself, and then saves.
12. **Unreachable branch:** the first branch of `HandleExpiredProduct` can never run from the controller.
13. **Redundant code:** `_ctx.Entry(p).State = Modified` appears in the `NORMAL` branch only, although the entity is already tracked.

### Hygiene
14. **Debug and dead code:** `Console.WriteLine(order)` and an unused `ids` list in the controller. In the tests: an unused `_mockDbSet`, an unused `ServiceProvider sp`, and a mock registered twice (singleton, then scoped).
15. **Naming:** the file is `MyController.cs` but the class is `OrdersController`. The tests are named `MyUnitTests.Test`. The project names spell the same word two ways (`DotNet` / `Dotnet`), and so do the test namespaces.
16. **Weak tests:** the integration test does not assert stock levels or notifications.
17. **Old framework:** `net7.0` is out of support.

---

## 10. Suggested refactoring approach

1. **Add tests that pin down the current behaviour first.** For each row of the tables in [§6](#processing-algorithm), assert the `Available` value and the notification calls on the mocked `INotificationService`. Inject a clock so the date rules are deterministic.
2. **Move all the rules out of the controller** into an order-processing service. The controller then only loads the order, returns 404 when it is missing, delegates the work and maps the response.
3. **Replace the type `if/else` chain** with one handler per product type, chosen by an enum (`NORMAL`, `SEASONAL`, `EXPIRABLE`).
4. **Save once per order,** so the order is processed as a single unit of work.
5. **Clean up** the hygiene items in [§9](#9-code-quality-issues-refactoring-targets), without touching the [frozen files](#7-frozen-files-do-not-modify).

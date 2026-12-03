# Spec: Refactor Merjane order processing without regression

From: [intent.md](intent.md) (approved 2026-12-02) · Baseline: commit `389b304` on `master` · Skills applied: none (no policy skills in this repo) · Status: approved 2026-12-02 (flagged concerns resolved below)

## Requirements

The requirements describe the behaviour of the **current code**, quirks included (intent, decision 1). Each one maps to at least one test, and that test must pass on the baseline commit *before* any refactoring.

The requirements use these definitions:
- **`today`** = `DateTime.Now.Date`, which is midnight today.
- **`now`** = `DateTime.Now`.
- A comparison with a `null` date is **false**, following C# lifted-operator semantics.

### Order

| # | Requirement |
|---|---|
| R1 | `POST /orders/{id}/processOrder` for an existing order returns **200** with body `{ "id": <id> }`. |
| R2 | For an order ID that does not exist, the same call returns **500** (kept: intent 1f). |
| R3 | Each product in the order is processed once and independently of the others: the result for one product never depends on another. |
| R4 | A product's changes are saved before the next product is processed. If a later product fails, the earlier products' changes stay saved (see [Flagged concerns](#flagged-concerns) #1). |

### NORMAL

| # | Requirement |
|---|---|
| R5 | `available > 0` → `available` decreases by 1. No notification. |
| R6 | `available ≤ 0` and `leadTime > 0` → `SendDelayNotification(leadTime, name)`. `available` and `leadTime` are unchanged. |
| R7 | `available ≤ 0` and `leadTime ≤ 0` → no change and no notification (kept: intent 1c). |

### SEASONAL

The rules are evaluated in order, and the first match wins.

| # | Condition | Effect |
|---|---|---|
| R8 | `today > seasonStart` **and** `today < seasonEnd` **and** `available > 0` | `available` decreases by 1. No notification. |
| R9 | `now + leadTime days > seasonEnd` | `SendOutOfStockNotification(name)`, then `available = 0`. |
| R10 | `seasonStart > now` | `SendOutOfStockNotification(name)`. `available` unchanged (kept: intent 1b). |
| R11 | otherwise | `SendDelayNotification(leadTime, name)`. `available` unchanged. |

R8 uses strict comparisons against `today`, so a product is not in season on its first or last day (kept: intent 1e). R9 and R10 compare against `now`, which includes the time of day, not `today`.

### EXPIRABLE

| # | Condition | Effect |
|---|---|---|
| R12 | `available > 0` **and** `expiryDate > today` | `available` decreases by 1. No notification. |
| R13 | otherwise, with `expiryDate` set | `SendExpirationNotification(name, expiryDate)`, then `available = 0`. This also applies when the product is only out of stock and not expired (kept: intent 1a). |
| R14 | otherwise, with `expiryDate` `null` | The request fails with **500**. Products processed earlier in the order keep their saved changes (R4). |

### Other types

| # | Requirement |
|---|---|
| R15 | A product whose `type` is not exactly `NORMAL`, `SEASONAL` or `EXPIRABLE` (case-sensitive, including `null`) is not changed and triggers no notification (kept: intent 1d). |

### Constraints carried from the intent

| # | Requirement |
|---|---|
| R16 | Notifications go only through `INotificationService`, with the arguments listed above. The three frozen files are unchanged. |
| R17 | The API contract (route, method, status codes, response body) and the database schema are unchanged. |

## Design

### API and data model

Both are unchanged (R17). The design adds no endpoint, payload, column or migration.

### Layers

```
HTTP            OrdersController            Calls the service, returns ProcessOrderResponse. No rules.
                      │
Application     OrderProcessingService      Loads the order, sends each product to its handler,
                      │                     saves after each product (R4).
                      ▼
Domain rules    IProductHandler  ──  NormalProductHandler      (R5–R7)
                (chosen by type)     SeasonalProductHandler    (R8–R11)
                                     ExpirableProductHandler   (R12–R14)
                      │              unknown type → skipped    (R15)
                      ▼
Data access     IOrderRepository → AppDbContext (EF Core InMemory, unchanged)

Cross-cutting   IDateTimeProvider (replaces DateTime.Now)   INotificationService (frozen)
```

### Design decisions

- **One handler per product type** replaces the `if/else` chain. Each handler holds every rule for its type, so a reader finds all of a product type's behaviour in one file. Today, the SEASONAL and EXPIRABLE rules are split between the controller and `ProductService`.
- **Type names are defined once** as constants (`ProductTypes.Normal`, …). The column stays a `string`, so there is no migration and no enum conversion.
- **Time comes from an injected `IDateTimeProvider`.** On `net7.0`, the built-in `TimeProvider` is not available (it needs .NET 8, or an extra package), and a one-method interface is simpler than adding a dependency.
- **`IOrderRepository`** hides EF Core from the application layer, which addresses the brief's « séparation des couches ».
- **An unknown order still returns 500 (R2).** The service throws when the order is not found, and nothing catches that exception. A named exception documents the behaviour, where the original relied on a hidden `NullReferenceException`.
- **Removed, because they have no business effect:**
  - `Console.WriteLine(order)` and the unused `ids` list
  - the redundant `Entry(p).State = Modified`
  - `NotifyDelay` reassigning `leadTime` to itself
  - the unreachable first branch of `HandleExpiredProduct` (proof in [Calculations](#calculations))
- **`ProductService` is removed.** Its logic moves into the handlers, and `MyUnitTests` is rewritten as handler tests (intent decision 3).

## Calculations

### Why the first branch of `HandleExpiredProduct` can never run

The controller only calls `HandleExpiredProduct` when `available > 0 && expiryDate > today` is **false**. That branch needs `available > 0 && expiryDate > now`. Because `now ≥ today`, `expiryDate > now` implies `expiryDate > today`. So the branch's condition can only be true when the controller's condition is also true, and in that case the controller never calls the method. Removing the branch changes nothing.

### Worked example: the integration test data set

| Product | Type | Before | Requirement | After | Notification |
|---|---|---|---|---|---|
| USB Cable | NORMAL | 30, lead 15 | R5 | 29 | — |
| USB Dongle | NORMAL | 0, lead 10 | R6 | 0 | Delay(10, "USB Dongle") |
| Butter | EXPIRABLE | 30, expires now + 26 d | R12 | 29 | — |
| Milk | EXPIRABLE | 6, expired now − 2 d | R13 | 0 | Expiration("Milk", expiry) |
| Watermelon | SEASONAL | 30, season now − 2 d → now + 58 d | R8 | 29 | — |
| Grapes | SEASONAL | 30, lead 15, season now + 180 d → now + 240 d | R10 | 30 | OutOfStock("Grapes") |

### Boundary cases (each one needs a test)

| Case | Input | Expected | Requirement |
|---|---|---|---|
| Season starts today | `seasonStart = today`, in stock | Not in season → falls through to R9–R11 | R8 |
| Season ends today | `seasonEnd = today`, in stock | Not in season → R9 (if `leadTime ≥ 0`, `now + leadTime > seasonEnd` is true after midnight) | R8, R9 |
| Restock arrives exactly at season end | `now + leadTime days == seasonEnd` | Not `>`, so R10 or R11 applies. Only testable with a fixed clock, so this is a handler unit test after the refactoring, not a baseline test. | R9 |
| Expires today | `expiryDate = today` | `expiryDate > today` is false → R13 | R12, R13 |
| Expirable out of stock, not expired | `available = 0`, `expiryDate = today + 10 d` | Expiration notification, `available = 0` | R13 |
| Seasonal with null dates | `seasonStart = seasonEnd = null`, `available = 0` | R9 and R10 are false → R11 delay notification | R11 |

### Testing time-dependent rules

Tests that run against the baseline cannot inject a clock, because the original code calls `DateTime.Now` directly. Those tests use dates relative to `DateTime.Now` or `DateTime.Today`, at least one day away from a boundary, except for the boundary tests, which use `DateTime.Today` exactly. After the refactoring, the handler unit tests use a fixed `IDateTimeProvider`.

## Acceptance criteria

- [ ] Every requirement R1–R17 has at least one named test.
- [ ] Those tests pass on the baseline `389b304`. This is committed first, before any production code changes.
- [ ] The same tests pass after each refactoring commit.
- [ ] `dotnet test` is green on `net7.0`.
- [ ] `git diff 389b304 --stat` shows no change to `INotificationService.cs`, `NotificationService.cs` or `SequentialCollectionDefinition.cs`.
- [ ] `OrdersController` contains no business rule and no reference to `AppDbContext`.
- [ ] No `DateTime.Now` remains in production code outside the `IDateTimeProvider` implementation.
- [ ] The product type strings appear in one place only.
- [ ] The build has no new compiler warnings. A clean build of the baseline has 7 in production code (2 × CS8602, 4 × CS8604, 1 × CS8629). An earlier draft said 3, from an incremental build.
- [ ] The README lists the known issues (intent 1a–1f) and how to run the tests.
- [ ] The work is pushed to `adelphatech/merjane-refacto-dotnet` before the timebox ends.

## Flagged concerns

1. **Save per product or once per order (R4).** Saving once per order is the cleaner design. But under R14, a null `expiryDate` crashes mid-order, and the original code has already saved the earlier products' changes. A single save at the end would lose them, which is a behaviour change. **Decision:** keep one save per product, done in a single place (`OrderProcessingService`) rather than scattered across the handlers. Handlers change products but never save.
2. **R2 and R14 lock in 500 errors as expected behaviour.** This follows intent decision 1, but a reviewer may read tests asserting 500 as approving a bug. **Mitigation:** name the tests to say so (for example `UnknownOrder_ReturnsServerError_KnownIssue`) and list them in the README.
3. **Scope against the 2-hour timebox.** The design adds about 8 small files. If time runs short, the order of work in `plan.md` makes sure the behaviour tests, the controller extraction and the handlers land first. `IOrderRepository` and the README come last and can be cut.

## Open questions carried forward

None. Intent questions 1–5 are resolved in [intent.md](intent.md).

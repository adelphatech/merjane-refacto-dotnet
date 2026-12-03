# Plan: Refactor Merjane order processing without regression

From: [spec.md](spec.md) (approved 2026-12-02) · Baseline: `389b304` · Accepted by: repo owner on 2026-12-02 (push after every commit)

## Files that change

Production, in `Refacto.DotNet.Controllers/`. The folders follow the existing convention: interfaces in `Services/`, implementations in `Services/Impl/`.

| Path | Change | Why |
|---|---|---|
| `Entities/ProductTypes.cs` | new | The type strings `NORMAL`, `SEASONAL` and `EXPIRABLE`, defined in one place |
| `Services/IDateTimeProvider.cs`, `Services/Impl/SystemDateTimeProvider.cs` | new | Injectable clock that replaces `DateTime.Now` |
| `Services/ProductHandlers/IProductHandler.cs` | new | `ProductType` and `Handle(Product)`. Handlers change the product but never save. |
| `Services/ProductHandlers/{Normal,Seasonal,Expirable}ProductHandler.cs` | new | R5–R7, R8–R11, R12–R14 |
| `Services/IOrderProcessingService.cs`, `Services/Impl/OrderProcessingService.cs` | new | Loads the order, picks a handler by type, skips unknown types (R15), saves after each product (R4) |
| `Services/OrderNotFoundException.cs` | new | Named cause of the 500 for an unknown order (R2). Deliberately not caught. |
| `Database/Repositories/IOrderRepository.cs`, `OrderRepository.cs` | new | `GetWithItems(id)` and `SaveChanges()`. Keeps EF Core out of the service. |
| `Controllers/MyController.cs` → `Controllers/OrdersController.cs` | renamed, changed | The file name matches the class. The controller only calls the service. |
| `Services/Impl/ProductService.cs` | deleted | Its logic moves into the handlers |
| `Program.cs` | changed | DI registrations for the new services |
| `README.md` | changed | Adds the known issues (intent 1a–1f) and how to run the tests. The French rules are kept as they are. |

Tests, in `Refacto.Dotnet.Controllers.Tests/`. All test files use the `Refacto.Dotnet.Controllers.Tests` namespace root.

| Path | Change | Why |
|---|---|---|
| `Controllers/OrderApiTestBase.cs` | new | The existing factory, DB reset and mock setup, shared by the API tests |
| `Controllers/ProcessOrder{,Normal,Seasonal,Expirable}Tests.cs` | new | Baseline tests through HTTP, one per requirement (R1–R17) |
| `Controllers/MyControllerIntegrationTests.cs` | deleted | Replaced by the files above. Its six-product data set becomes the R3 test. |
| `Services/MyUnitTests.cs` → `Services/ProductHandlers/*HandlerTests.cs` | replaced | Handler unit tests with a fixed clock, including the exact-boundary cases |
| `Services/OrderProcessingServiceTests.cs` | new (added in step 5) | Unit tests for the service: not found, one save per product, unknown types. Made possible by `IOrderRepository`. |
| `Controllers/SequentialCollectionDefinition.cs` | **unchanged** | Frozen |

## Order of work

Each step ends with `dotnet test` green and one commit.

| # | Commit | Content | Can be cut if short on time |
|---|---|---|---|
| 0 | `docs: add documentation, intent, spec and plan` | `DOCUMENTATION.md` and `intent/{intent,spec,plan}.md`. `input-intent.md` is excluded locally. | No |
| 1 | `test: lock current order-processing behaviour` | The baseline API tests, run against **unchanged** production code | **No: this is the regression proof** |
| 2 | `refactor: introduce clock and product type constants` | `IDateTimeProvider` and `ProductTypes`, used in the existing code | No |
| 3 | `refactor: extract one handler per product type` | Handlers, handler unit tests, `ProductService` deleted. The controller still loops over the products. | No |
| 4 | `refactor: move order processing out of the controller` | `OrderProcessingService`, `OrderNotFoundException`, the thin controller, the file rename | No |
| 5 | `refactor: add order repository` | `IOrderRepository`, so the service no longer uses `AppDbContext` | Yes |
| 6 | `docs: list known issues and test instructions` | `README.md` | Yes |
| 7 | push to `origin/master` | | **Never cut. Push after every step if the timer is close.** |

`SeasonalProductHandler.Handle` (step 3) is a candidate for you to write yourself: it has the trickiest date rules (R8–R11). If you'd rather not, Claude writes it.

## Risks

| Risk | Mitigation |
|---|---|
| **Order of the items.** The R4 test needs the NORMAL product processed before the product that crashes. `Items` has no guaranteed order. | The InMemory provider returns items in insertion order. Seed the products in the intended order. If that turns out to be flaky, assert only the outcome that doesn't depend on order (the request returns 500). |
| **Clock drift.** Baseline tests use the real clock, and a run near midnight could cross a date boundary. | Keep dates at least one day from any boundary. Boundary tests use `DateTime.Today` exactly. Exact-equality cases are handler tests with a fixed clock only. |
| **`now` vs `today`.** The original rules mix the two (R8 and R12 use `today`; R9, R10 and R13 use `now`). | `IDateTimeProvider` exposes only `Now`, and handlers compute `today` as `Now.Date` where the spec says `today`. Each comparison is covered by a test. |
| **DI override.** The test mock of `INotificationService` must still replace the real one after the `Program.cs` changes. | `OrderApiTestBase` keeps the current override, and every step runs the full test suite. |
| **Riskiest step: 3.** The logic moves out of two files at once. | Step 1's tests run unchanged through steps 3–5. Any change in behaviour fails them. |

Options considered and rejected:
- **An enum for `Type`:** needs a value converter on the string column.
- **`TimeProvider`:** needs .NET 8 or an extra package.
- **One save per order:** spec concern #1.
- **Catching `OrderNotFoundException` and returning 404:** intent decision 1f.

## Proof

| Check | How |
|---|---|
| No regression | The step-1 tests pass on `389b304` (before) **and** after every later step. `git log` shows the tests committed before the refactoring. |
| Every requirement is covered | Each requirement R1–R17 has at least one test that names the requirement in its name or a comment (`// R9`). |
| Frozen files unchanged | `git diff 389b304 --stat -- '*INotificationService.cs' '*NotificationService.cs' '*SequentialCollectionDefinition.cs'` prints nothing. |
| No rules in the controller | `OrdersController` references neither `AppDbContext` nor `Product`. |
| Clock injected | `grep -rn "DateTime.Now" Refacto.DotNet.Controllers --include=*.cs` matches only `SystemDateTimeProvider.cs`. |
| Type strings in one place | `grep -rn '"NORMAL"\|"SEASONAL"\|"EXPIRABLE"' Refacto.DotNet.Controllers` matches only `ProductTypes.cs`. |
| No new warnings | `dotnet build` shows no more than the 7 baseline warnings, and ideally none. |
| Delivered | `git status` is clean and `git log origin/master` shows every commit. |

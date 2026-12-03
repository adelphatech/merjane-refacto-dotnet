# Intent: Refactor Merjane order processing without regression

Source: refactoring test brief ([input-intent.md](input-intent.md)) · Author: Claude, from the brief · Status: approved 2026-12-02 (open questions resolved below)

## Problem

Hamid, who has since left, built Merjane's inventory system. The code works, but it is hard for the next developer to understand, test or change. The brief asks:

> « Refactorer le code tout en t'assurant qu'il n'y a pas de régression. »
> *Refactor the code while making sure there is no regression.*

The business rules, in the originator's words (cahier des charges):

| Rule | Originator's words | English |
|---|---|---|
| Stock | « Tous les produits ont une valeur available qui désigne le nombre d'unités disponibles en stock. » | Every product has an `available` value: the number of units in stock. |
| Lead time | « Tous les produits ont une valeur leadTime qui désigne le nombre de jours nécessaires pour le réapprovisionnement. » | Every product has a `leadTime` value: the number of days needed to restock. |
| Order | « À la fin de chaque commande, notre système décrémente la valeur available pour chaque produit commandé. » | At the end of every order, the system decrements `available` for each ordered product. |
| NORMAL | « Lorsqu'ils sont en rupture de stock, un délai est simplement annoncé aux clients. » | When out of stock, customers are simply told about a delay. |
| SEASONAL | « Lorsqu'ils sont en rupture de stock, un délai est annoncé aux clients, mais si ce délai dépasse la saison de disponibilité, le produit est considéré comme non disponible. Quand le produit est considéré comme non disponible, les clients sont notifiés de cette indisponibilité. » | Only available during part of the year. When out of stock, a delay is announced, but if the delay goes past the season, the product is considered unavailable and customers are notified. |
| EXPIRABLE | « Ils peuvent être vendus normalement tant qu'ils n'ont pas expiré, mais ne sont plus disponibles une fois la date d'expiration passée. » | They sell normally until they expire, and are no longer available once the expiry date has passed. |

The change affects two groups: customers, who rely on the delay, unavailability and expiration notifications, and the developers who have to maintain this code.

## Proposed outcome

The order-processing behaviour stays exactly the same, but the code becomes one that another developer can understand quickly, and tests cover every business case.

The brief names four evaluation criteria, and each one says how we will know the work succeeded:

| Criterion | Originator's words | How we will know |
|---|---|---|
| Tests | « La couverture des différents cas métiers. » | Every row of the business rules above, including its out-of-stock and date-boundary cases, has a test. |
| Functional | « Pas de régression par rapport au code existant. » | The same behaviour tests pass against the original code and against the refactored code. |
| Complexity | « Respect des bonnes pratiques (eg. SRP) et architecture de code. Une attention particulière sera apportée au respect de la séparation des couches. » | Each class has one responsibility, and the HTTP, business and data-access layers are separate. |
| Readability | « Combien de temps mettrait un autre développeur pour comprendre ton code. » | A developer new to the code can follow how an order is processed without reading every file. |

The deliverable is a link to a public repository, preferably a fork of the repository provided, sent in reply to the brief's email.

## Affected users and systems

- **Customers:** receive delay, unavailability and expiration notifications.
- **Endpoint:** `POST /orders/{orderId}/processOrder` (`OrdersController`, in [MyController.cs](../Refacto.DotNet.Controllers/Controllers/MyController.cs)).
- **Business logic:** [ProductService.cs](../Refacto.DotNet.Controllers/Services/Impl/ProductService.cs), plus the rules currently written inside the controller.
- **Notification contract:** `INotificationService` / `NotificationService` (frozen, see Constraints).
- **Data:** the `Product` and `Order` entities and `AppDbContext`, on the EF Core InMemory database.
- **Tests:** the test skeletons provided (`MyUnitTests`, `MyControllerIntegrationTests`).
- **Reviewer:** the Theodo reviewer who receives the repository link.

## Constraints

- **Timebox: two hours,** including the time needed to push. The code must be pushed before the timebox ends, even if the work is incomplete.
- **No regression** compared with the existing code.
- **Do not modify** classes marked `// WARN: Should not be changed during the exercise`:
  - [INotificationService.cs](../Refacto.DotNet.Controllers/Services/INotificationService.cs)
  - [NotificationService.cs](../Refacto.DotNet.Controllers/Services/Impl/NotificationService.cs)
  - [SequentialCollectionDefinition.cs](../Refacto.Dotnet.Controllers.Tests/Controllers/SequentialCollectionDefinition.cs)
- **Ignore database migrations** ([README.md](../README.md)).
- **Tests run with `dotnet test`** ([README.md](../README.md)).
- **Delivery:** a public repository, preferably a fork of the one provided.
- **Environment:** the projects target `net7.0`. The .NET 7.0.20 runtimes (NETCore and AspNetCore) are installed on this machine, and `dotnet test` passes 2/2 on the original code.

## Out of scope

- Database migrations, and any real (non-in-memory) database.
- Changes to the notification contract, and actually sending notifications.
- New features: new endpoints (such as creating orders), quantities per order item, new product types.
- Changes to the business rules, unless open question 1 decides otherwise.

## Open questions

All five are resolved. Each decision follows its question.

1. **"No regression" or "matches the cahier des charges"?** Where the current code and the written rules disagree, which one should the refactored code follow? Disagreements found so far:
   - a. An **EXPIRABLE** product that is out of stock but *not* expired gets an *expiration* notification and is set to `available = 0` ([ProductService.cs:43-56](../Refacto.DotNet.Controllers/Services/Impl/ProductService.cs#L43-L56)). The rules only describe expired products.
   - b. A **SEASONAL** product ordered *before* its season starts gets an out-of-stock notification ([ProductService.cs:32-36](../Refacto.DotNet.Controllers/Services/Impl/ProductService.cs#L32-L36)). The rules only describe a delay that runs past the end of the season.
   - c. A **NORMAL** product that is out of stock with `leadTime = 0` triggers nothing ([MyController.cs:46-50](../Refacto.DotNet.Controllers/Controllers/MyController.cs#L46-L50)). The rules say a delay is always announced.
   - d. A product with an unknown or missing type is skipped without any notification. The rules do not mention this case.
   - e. The season check uses strict comparisons, so a product is not "in season" on its first or last day ([MyController.cs:55](../Refacto.DotNet.Controllers/Controllers/MyController.cs#L55)). Is that intended?
   - f. An unknown order ID returns **500** (null dereference) rather than 404. Would returning 404 count as a regression or as a fix?

   **Decision:** keep the current behaviour for **all** of a–f, including the 500 for an unknown order. The brief judges regressions « par rapport au code existant », so the existing code is the reference. Each discrepancy is covered by a test that locks in today's behaviour and is listed in the README as a known issue, not fixed.
2. **Can the target framework change?** .NET 7 is out of support and missing on this machine. Upgrading changes the `.csproj` files, which the reviewer may not expect.

   **Decision:** no. Keep `net7.0` and the current package versions, and install the .NET 7 runtime locally.
3. **Can the test skeletons be renamed or restructured?** Only `SequentialCollectionDefinition` is frozen, but `MyUnitTests.Test` and `MyControllerIntegrationTests` were provided as starting points.

   **Decision:** yes. Rename and restructure them for readability. `SequentialCollectionDefinition` stays untouched.
4. **Where is the upstream repository?** The brief's « Lien » is a placeholder, and this local copy is not a git repository. A fork and a public remote are needed before the timebox ends.

   **Decision:** the public fork [adelphatech/merjane-refacto-dotnet](https://github.com/adelphatech/merjane-refacto-dotnet) (from `omar-bennouna-nw/merjane-refacto-dotnet`, branch `master`). The local folder is a checkout of that fork.
5. **Does the reviewer read the commit history?** If so, the order of the commits (tests first, then refactoring steps) is part of the deliverable.

   **Decision:** assume yes. First commit the tests that lock in current behaviour and pass on the original code, then make one commit per refactoring step.

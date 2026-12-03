using Refacto.DotNet.Controllers.Entities;

namespace Refacto.DotNet.Controllers.Services.ProductHandlers
{
    /// <summary>
    /// SEASONAL products: sold only during their season. When they can't be sold, customers get a
    /// delay notification, or an out-of-stock notification if the restock would miss the season
    /// (spec R8–R11). The rules are checked in order and the first match wins.
    /// </summary>
    public class SeasonalProductHandler : IProductHandler
    {
        private readonly INotificationService _notifications;
        private readonly IDateTimeProvider _clock;

        public SeasonalProductHandler(INotificationService notifications, IDateTimeProvider clock)
        {
            _notifications = notifications;
            _clock = clock;
        }

        public string ProductType => ProductTypes.Seasonal;

        public void Handle(Product product)
        {
            DateTime now = _clock.Now;

            if (IsInSeason(product, today: now.Date) && product.Available > 0)
            {
                product.Available -= 1;
                return;
            }

            bool restockArrivesAfterSeasonEnds = now.AddDays(product.LeadTime) > product.SeasonEndDate;
            if (restockArrivesAfterSeasonEnds)
            {
                _notifications.SendOutOfStockNotification(product.Name!);
                product.Available = 0;
                return;
            }

            // Known issue (intent 1b): ordering before the season starts is reported as out of stock.
            bool seasonNotStarted = product.SeasonStartDate > now;
            if (seasonNotStarted)
            {
                _notifications.SendOutOfStockNotification(product.Name!);
                return;
            }

            _notifications.SendDelayNotification(product.LeadTime, product.Name!);
        }

        /// <summary>
        /// Strictly between the season dates. Known issue (intent 1e): the first and last days are excluded.
        /// A missing date makes the comparison false, so the product is never in season.
        /// </summary>
        private static bool IsInSeason(Product product, DateTime today)
        {
            return today > product.SeasonStartDate && today < product.SeasonEndDate;
        }
    }
}

using Refacto.DotNet.Controllers.Entities;

namespace Refacto.DotNet.Controllers.Services.ProductHandlers
{
    /// <summary>EXPIRABLE products: sold until the expiry date, then removed from stock (spec R12–R14).</summary>
    public class ExpirableProductHandler : IProductHandler
    {
        private readonly INotificationService _notifications;
        private readonly IDateTimeProvider _clock;

        public ExpirableProductHandler(INotificationService notifications, IDateTimeProvider clock)
        {
            _notifications = notifications;
            _clock = clock;
        }

        public string ProductType => ProductTypes.Expirable;

        public void Handle(Product product)
        {
            DateTime today = _clock.Now.Date;

            if (product.Available > 0 && product.ExpiryDate > today)
            {
                product.Available -= 1;
                return;
            }

            // Known issue (intent 1a): also reached when the product is only out of stock, not expired.
            // Known issue (spec R14): a missing expiry date throws here, and the request fails with 500.
            _notifications.SendExpirationNotification(product.Name!, product.ExpiryDate!.Value);
            product.Available = 0;
        }
    }
}

using Refacto.DotNet.Controllers.Entities;

namespace Refacto.DotNet.Controllers.Services.ProductHandlers
{
    /// <summary>NORMAL products: when out of stock, customers are told about the restock delay (spec R5–R7).</summary>
    public class NormalProductHandler : IProductHandler
    {
        private readonly INotificationService _notifications;

        public NormalProductHandler(INotificationService notifications)
        {
            _notifications = notifications;
        }

        public string ProductType => ProductTypes.Normal;

        public void Handle(Product product)
        {
            if (product.Available > 0)
            {
                product.Available -= 1;
                return;
            }

            // Known issue (intent 1c): with no lead time, no delay is announced at all.
            if (product.LeadTime > 0)
            {
                _notifications.SendDelayNotification(product.LeadTime, product.Name!);
            }
        }
    }
}

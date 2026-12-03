using Refacto.DotNet.Controllers.Database.Repositories;
using Refacto.DotNet.Controllers.Entities;
using Refacto.DotNet.Controllers.Services.ProductHandlers;

namespace Refacto.DotNet.Controllers.Services.Impl
{
    public class OrderProcessingService : IOrderProcessingService
    {
        private readonly IOrderRepository _orders;
        private readonly IReadOnlyDictionary<string, IProductHandler> _handlersByType;

        public OrderProcessingService(IOrderRepository orders, IEnumerable<IProductHandler> handlers)
        {
            _orders = orders;
            _handlersByType = handlers.ToDictionary(h => h.ProductType);
        }

        public void ProcessOrder(long orderId)
        {
            Order order = _orders.GetWithItems(orderId) ?? throw new OrderNotFoundException(orderId);

            // GetWithItems always loads the collection, so Items is never null here.
            foreach (Product product in order.Items!)
            {
                ProcessProduct(product);

                // Saved after each product on purpose: if a later product fails,
                // the earlier products keep their changes (spec R4).
                _orders.SaveChanges();
            }
        }

        private void ProcessProduct(Product product)
        {
            // Known issue (intent 1d): unknown or missing types are skipped silently.
            if (product.Type != null && _handlersByType.TryGetValue(product.Type, out IProductHandler? handler))
            {
                handler.Handle(product);
            }
        }
    }
}

using Refacto.DotNet.Controllers.Entities;

namespace Refacto.DotNet.Controllers.Database.Repositories
{
    public interface IOrderRepository
    {
        /// <summary>The order with its products loaded, or <c>null</c> if it does not exist.</summary>
        Order? GetWithItems(long orderId);

        /// <summary>Persists every change made to loaded orders and products.</summary>
        void SaveChanges();
    }
}

namespace Refacto.DotNet.Controllers.Services
{
    public interface IOrderProcessingService
    {
        /// <summary>
        /// Applies its product type's rules to every product in the order.
        /// Throws <see cref="OrderNotFoundException"/> when the order does not exist.
        /// </summary>
        void ProcessOrder(long orderId);
    }
}

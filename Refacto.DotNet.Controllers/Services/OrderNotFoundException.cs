namespace Refacto.DotNet.Controllers.Services
{
    /// <summary>
    /// Thrown when an order does not exist. Known issue (intent 1f): it is deliberately not
    /// caught, so the API keeps answering 500 rather than 404, as the original code did.
    /// </summary>
    public class OrderNotFoundException : Exception
    {
        public OrderNotFoundException(long orderId) : base($"Order {orderId} was not found.")
        {
        }
    }
}

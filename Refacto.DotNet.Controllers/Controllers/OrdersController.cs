using Microsoft.AspNetCore.Mvc;
using Refacto.DotNet.Controllers.Dtos.Product;
using Refacto.DotNet.Controllers.Services;

namespace Refacto.DotNet.Controllers.Controllers
{
    [ApiController]
    [Route("orders")]
    public class OrdersController : ControllerBase
    {
        private readonly IOrderProcessingService _orderProcessing;

        public OrdersController(IOrderProcessingService orderProcessing)
        {
            _orderProcessing = orderProcessing;
        }

        [HttpPost("{orderId}/processOrder")]
        [ProducesResponseType(200)]
        public ActionResult<ProcessOrderResponse> ProcessOrder(long orderId)
        {
            _orderProcessing.ProcessOrder(orderId);
            return new ProcessOrderResponse(orderId);
        }
    }
}

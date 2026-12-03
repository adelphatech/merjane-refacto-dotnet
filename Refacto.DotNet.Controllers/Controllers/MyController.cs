using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Refacto.DotNet.Controllers.Database.Context;
using Refacto.DotNet.Controllers.Dtos.Product;
using Refacto.DotNet.Controllers.Entities;
using Refacto.DotNet.Controllers.Services.ProductHandlers;

namespace Refacto.DotNet.Controllers.Controllers
{
    [ApiController]
    [Route("orders")]
    public class OrdersController : ControllerBase
    {
        private readonly IReadOnlyDictionary<string, IProductHandler> _handlersByType;
        private readonly AppDbContext _ctx;

        public OrdersController(IEnumerable<IProductHandler> handlers, AppDbContext ctx)
        {
            _handlersByType = handlers.ToDictionary(h => h.ProductType);
            _ctx = ctx;
        }

        [HttpPost("{orderId}/processOrder")]
        [ProducesResponseType(200)]
        public ActionResult<ProcessOrderResponse> ProcessOrder(long orderId)
        {
            Order? order = _ctx.Orders
                .Include(o => o.Items)
                .SingleOrDefault(o => o.Id == orderId);

            foreach (Product product in order!.Items!)
            {
                if (product.Type != null && _handlersByType.TryGetValue(product.Type, out IProductHandler? handler))
                {
                    handler.Handle(product);
                    _ = _ctx.SaveChanges();
                }
            }

            return new ProcessOrderResponse(order.Id);
        }
    }
}

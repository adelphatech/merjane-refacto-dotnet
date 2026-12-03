using Microsoft.EntityFrameworkCore;
using Refacto.DotNet.Controllers.Database.Context;
using Refacto.DotNet.Controllers.Entities;

namespace Refacto.DotNet.Controllers.Database.Repositories
{
    public class OrderRepository : IOrderRepository
    {
        private readonly AppDbContext _ctx;

        public OrderRepository(AppDbContext ctx)
        {
            _ctx = ctx;
        }

        public Order? GetWithItems(long orderId)
        {
            return _ctx.Orders
                .Include(o => o.Items)
                .SingleOrDefault(o => o.Id == orderId);
        }

        public void SaveChanges()
        {
            _ = _ctx.SaveChanges();
        }
    }
}

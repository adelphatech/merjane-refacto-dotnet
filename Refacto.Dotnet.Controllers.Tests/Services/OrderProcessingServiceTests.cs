using Moq;
using Refacto.DotNet.Controllers.Database.Repositories;
using Refacto.DotNet.Controllers.Entities;
using Refacto.DotNet.Controllers.Services;
using Refacto.DotNet.Controllers.Services.Impl;
using Refacto.DotNet.Controllers.Services.ProductHandlers;

namespace Refacto.Dotnet.Controllers.Tests.Services
{
    public class OrderProcessingServiceTests
    {
        private readonly Mock<IOrderRepository> _orders = new();
        private readonly Mock<IProductHandler> _normalHandler = new();
        private readonly OrderProcessingService _service;

        public OrderProcessingServiceTests()
        {
            _ = _normalHandler.Setup(h => h.ProductType).Returns(ProductTypes.Normal);
            _service = new OrderProcessingService(_orders.Object, new[] { _normalHandler.Object });
        }

        [Fact] // R2
        public void UnknownOrder_ThrowsOrderNotFound()
        {
            _ = _orders.Setup(o => o.GetWithItems(42)).Returns((Order?)null);

            _ = Assert.Throws<OrderNotFoundException>(() => _service.ProcessOrder(42));
        }

        [Fact] // R3, R4
        public void EachProduct_IsHandledThenSaved()
        {
            Product first = new() { Type = ProductTypes.Normal, Name = "A" };
            Product second = new() { Type = ProductTypes.Normal, Name = "B" };
            _ = _orders.Setup(o => o.GetWithItems(1)).Returns(new Order { Id = 1, Items = new List<Product> { first, second } });

            _service.ProcessOrder(1);

            _normalHandler.Verify(h => h.Handle(first), Times.Once());
            _normalHandler.Verify(h => h.Handle(second), Times.Once());
            _orders.Verify(o => o.SaveChanges(), Times.Exactly(2));
        }

        [Theory] // R15 — known issue (intent 1d)
        [InlineData("UNKNOWN")]
        [InlineData("normal")]
        [InlineData(null)]
        public void UnknownType_IsSkipped_KnownIssue(string? type)
        {
            Product product = new() { Type = type, Name = "Mystery" };
            _ = _orders.Setup(o => o.GetWithItems(1)).Returns(new Order { Id = 1, Items = new List<Product> { product } });

            _service.ProcessOrder(1);

            _normalHandler.Verify(h => h.Handle(It.IsAny<Product>()), Times.Never());
        }
    }
}

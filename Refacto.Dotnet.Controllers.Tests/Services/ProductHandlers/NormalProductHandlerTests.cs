using Moq;
using Refacto.DotNet.Controllers.Entities;
using Refacto.DotNet.Controllers.Services;
using Refacto.DotNet.Controllers.Services.ProductHandlers;

namespace Refacto.Dotnet.Controllers.Tests.Services.ProductHandlers
{
    public class NormalProductHandlerTests
    {
        private readonly Mock<INotificationService> _notifications = new();
        private readonly NormalProductHandler _handler;

        public NormalProductHandlerTests()
        {
            _handler = new NormalProductHandler(_notifications.Object);
        }

        [Fact] // R5
        public void InStock_DecrementsAvailable()
        {
            Product product = new() { Type = ProductTypes.Normal, Name = "USB Cable", Available = 30, LeadTime = 15 };

            _handler.Handle(product);

            Assert.Equal(29, product.Available);
            _notifications.VerifyNoOtherCalls();
        }

        [Fact] // R6
        public void OutOfStock_WithLeadTime_SendsDelayNotification_LeavesProductUnchanged()
        {
            Product product = new() { Type = ProductTypes.Normal, Name = "RJ45 Cable", Available = 0, LeadTime = 15 };

            _handler.Handle(product);

            Assert.Equal(0, product.Available);
            Assert.Equal(15, product.LeadTime);
            _notifications.Verify(n => n.SendDelayNotification(15, "RJ45 Cable"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact] // R7 — known issue (intent 1c)
        public void OutOfStock_WithoutLeadTime_DoesNothing_KnownIssue()
        {
            Product product = new() { Type = ProductTypes.Normal, Name = "RJ45 Cable", Available = 0, LeadTime = 0 };

            _handler.Handle(product);

            Assert.Equal(0, product.Available);
            _notifications.VerifyNoOtherCalls();
        }
    }
}

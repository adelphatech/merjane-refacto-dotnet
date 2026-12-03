using Moq;
using Refacto.DotNet.Controllers.Entities;
using Refacto.DotNet.Controllers.Services;
using Refacto.DotNet.Controllers.Services.ProductHandlers;

namespace Refacto.Dotnet.Controllers.Tests.Services.ProductHandlers
{
    /// <summary>Exact date boundaries for R12–R14, which need a fixed clock.</summary>
    public class ExpirableProductHandlerTests
    {
        private static readonly DateTime Now = FixedClock.DefaultNow;
        private static readonly DateTime Today = Now.Date;

        private readonly Mock<INotificationService> _notifications = new();
        private readonly ExpirableProductHandler _handler;

        public ExpirableProductHandlerTests()
        {
            _handler = new ExpirableProductHandler(_notifications.Object, new FixedClock(Now));
        }

        [Fact] // R12
        public void ExpiresTomorrow_InStock_DecrementsAvailable()
        {
            Product product = Milk(available: 6, expiryDate: Today.AddDays(1));

            _handler.Handle(product);

            Assert.Equal(5, product.Available);
            _notifications.VerifyNoOtherCalls();
        }

        [Fact] // R12: the rule compares with today's date, so a product expiring tonight is still sold
        public void ExpiresLaterToday_InStock_IsStillSold()
        {
            Product product = Milk(available: 6, expiryDate: Today.AddHours(23));

            _handler.Handle(product);

            Assert.Equal(5, product.Available);
            _notifications.VerifyNoOtherCalls();
        }

        [Fact] // R13: expiring at midnight today means already expired
        public void ExpiresAtStartOfToday_SendsExpirationNotification_SetsAvailableToZero()
        {
            Product product = Milk(available: 6, expiryDate: Today);

            _handler.Handle(product);

            Assert.Equal(0, product.Available);
            _notifications.Verify(n => n.SendExpirationNotification("Milk", Today), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact] // R13 — known issue (intent 1a)
        public void OutOfStock_NotExpired_SendsExpirationNotification_KnownIssue()
        {
            Product product = Milk(available: 0, expiryDate: Today.AddDays(10));

            _handler.Handle(product);

            Assert.Equal(0, product.Available);
            _notifications.Verify(n => n.SendExpirationNotification("Milk", Today.AddDays(10)), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact] // R14 — known issue: a missing expiry date throws before any notification
        public void NoExpiryDate_Throws_KnownIssue()
        {
            Product product = Milk(available: 0, expiryDate: null);

            _ = Assert.Throws<InvalidOperationException>(() => _handler.Handle(product));
            _notifications.VerifyNoOtherCalls();
        }

        private static Product Milk(int available, DateTime? expiryDate)
        {
            return new Product { Type = ProductTypes.Expirable, Name = "Milk", Available = available, LeadTime = 15, ExpiryDate = expiryDate };
        }
    }
}

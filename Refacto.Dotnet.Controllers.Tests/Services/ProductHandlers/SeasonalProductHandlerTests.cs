using Moq;
using Refacto.DotNet.Controllers.Entities;
using Refacto.DotNet.Controllers.Services;
using Refacto.DotNet.Controllers.Services.ProductHandlers;

namespace Refacto.Dotnet.Controllers.Tests.Services.ProductHandlers
{
    /// <summary>Exact date boundaries for R8–R11, which need a fixed clock.</summary>
    public class SeasonalProductHandlerTests
    {
        private static readonly DateTime Now = FixedClock.DefaultNow;
        private static readonly DateTime Today = Now.Date;

        private readonly Mock<INotificationService> _notifications = new();
        private readonly SeasonalProductHandler _handler;

        public SeasonalProductHandlerTests()
        {
            _handler = new SeasonalProductHandler(_notifications.Object, new FixedClock(Now));
        }

        [Fact] // R8
        public void InSeason_InStock_DecrementsAvailable()
        {
            Product product = Melon(available: 10, leadTime: 5, seasonStart: Today.AddDays(-1), seasonEnd: Today.AddDays(1));

            _handler.Handle(product);

            Assert.Equal(9, product.Available);
            _notifications.VerifyNoOtherCalls();
        }

        [Fact] // R8 → R11 — known issue (intent 1e): the first day of the season is excluded
        public void SeasonStartsToday_IsNotInSeason_KnownIssue()
        {
            Product product = Melon(available: 10, leadTime: 5, seasonStart: Today, seasonEnd: Today.AddDays(30));

            _handler.Handle(product);

            Assert.Equal(10, product.Available);
            _notifications.Verify(n => n.SendDelayNotification(5, "Melon"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact] // R9: the restock lands exactly at the end of the season, which is not "after"
        public void RestockArrivesExactlyAtSeasonEnd_SendsDelayNotification()
        {
            Product product = Melon(available: 0, leadTime: 5, seasonStart: Today.AddDays(-10), seasonEnd: Now.AddDays(5));

            _handler.Handle(product);

            Assert.Equal(0, product.Available);
            _notifications.Verify(n => n.SendDelayNotification(5, "Melon"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact] // R9: one tick later than the season end is too late
        public void RestockArrivesJustAfterSeasonEnd_SendsOutOfStockNotification_SetsAvailableToZero()
        {
            Product product = Melon(available: 0, leadTime: 5, seasonStart: Today.AddDays(-10), seasonEnd: Now.AddDays(5).AddTicks(-1));

            _handler.Handle(product);

            Assert.Equal(0, product.Available);
            _notifications.Verify(n => n.SendOutOfStockNotification("Melon"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact] // R10 — known issue (intent 1b); the comparison uses the time of day, not just the date
        public void SeasonStartsLaterToday_SendsOutOfStockNotification_StockUnchanged_KnownIssue()
        {
            Product product = Melon(available: 10, leadTime: 5, seasonStart: Now.AddHours(1), seasonEnd: Today.AddDays(90));

            _handler.Handle(product);

            Assert.Equal(10, product.Available);
            _notifications.Verify(n => n.SendOutOfStockNotification("Melon"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        [Fact] // R11
        public void InSeason_OutOfStock_RestockInTime_SendsDelayNotification()
        {
            Product product = Melon(available: 0, leadTime: 5, seasonStart: Today.AddDays(-10), seasonEnd: Today.AddDays(60));

            _handler.Handle(product);

            Assert.Equal(0, product.Available);
            _notifications.Verify(n => n.SendDelayNotification(5, "Melon"), Times.Once());
            _notifications.VerifyNoOtherCalls();
        }

        private static Product Melon(int available, int leadTime, DateTime? seasonStart, DateTime? seasonEnd)
        {
            return new Product
            {
                Type = ProductTypes.Seasonal,
                Name = "Melon",
                Available = available,
                LeadTime = leadTime,
                SeasonStartDate = seasonStart,
                SeasonEndDate = seasonEnd,
            };
        }
    }
}

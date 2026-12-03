using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Moq;
using Refacto.DotNet.Controllers.Entities;

namespace Refacto.Dotnet.Controllers.Tests.Controllers
{
    /// <summary>
    /// SEASONAL products (spec R8–R11). These run on the real clock, so dates stay at least
    /// one day from a boundary, except the boundary tests, which use <c>Today</c> exactly.
    /// </summary>
    [Collection("Sequential")]
    public class ProcessOrderSeasonalTests : OrderApiTestBase
    {
        public ProcessOrderSeasonalTests(WebApplicationFactory<Program> factory) : base(factory)
        {
        }

        [Fact] // R8
        public async Task InSeason_InStock_DecrementsAvailable_WithoutNotification()
        {
            Product product = Seasonal(available: 30, leadTime: 15, seasonStart: Today.AddDays(-2), seasonEnd: Today.AddDays(58));

            await ProcessAsync(product);

            Assert.Equal(29, Reload(product).Available);
            Notifications.VerifyNoOtherCalls();
        }

        [Fact] // R8 boundary → R11: the first day of the season is not "in season" (intent decision 1e)
        public async Task SeasonStartsToday_IsNotInSeason_SendsDelayNotification_KnownIssue()
        {
            Product product = Seasonal(available: 10, leadTime: 5, seasonStart: Today, seasonEnd: Today.AddDays(30), name: "Melon");

            await ProcessAsync(product);

            Assert.Equal(10, Reload(product).Available);
            Notifications.Verify(n => n.SendDelayNotification(5, "Melon"), Times.Once());
            Notifications.VerifyNoOtherCalls();
        }

        [Fact] // R8 boundary → R9: the last day of the season is not "in season" (intent decision 1e)
        public async Task SeasonEndsToday_IsNotInSeason_SendsOutOfStockNotification_KnownIssue()
        {
            Product product = Seasonal(available: 10, leadTime: 0, seasonStart: Today.AddDays(-30), seasonEnd: Today, name: "Melon");

            await ProcessAsync(product);

            Assert.Equal(0, Reload(product).Available);
            Notifications.Verify(n => n.SendOutOfStockNotification("Melon"), Times.Once());
            Notifications.VerifyNoOtherCalls();
        }

        [Fact] // R9
        public async Task OutOfStock_RestockAfterSeasonEnd_SendsOutOfStockNotification()
        {
            Product product = Seasonal(available: 0, leadTime: 10, seasonStart: Today.AddDays(-10), seasonEnd: Today.AddDays(5), name: "Melon");

            await ProcessAsync(product);

            Assert.Equal(0, Reload(product).Available);
            Notifications.Verify(n => n.SendOutOfStockNotification("Melon"), Times.Once());
            Notifications.VerifyNoOtherCalls();
        }

        [Fact] // R10 — known issue: out-of-stock notification before the season starts (intent decision 1b)
        public async Task SeasonNotStarted_SendsOutOfStockNotification_StockUnchanged_KnownIssue()
        {
            Product product = Seasonal(available: 30, leadTime: 15, seasonStart: Today.AddDays(180), seasonEnd: Today.AddDays(240), name: "Grapes");

            await ProcessAsync(product);

            Assert.Equal(30, Reload(product).Available);
            Notifications.Verify(n => n.SendOutOfStockNotification("Grapes"), Times.Once());
            Notifications.VerifyNoOtherCalls();
        }

        [Fact] // R11
        public async Task InSeason_OutOfStock_RestockInTime_SendsDelayNotification()
        {
            Product product = Seasonal(available: 0, leadTime: 5, seasonStart: Today.AddDays(-10), seasonEnd: Today.AddDays(60), name: "Melon");

            await ProcessAsync(product);

            Assert.Equal(0, Reload(product).Available);
            Notifications.Verify(n => n.SendDelayNotification(5, "Melon"), Times.Once());
            Notifications.VerifyNoOtherCalls();
        }

        [Fact] // R11 — null season dates make every date comparison false
        public async Task NoSeasonDates_OutOfStock_SendsDelayNotification()
        {
            Product product = Seasonal(available: 0, leadTime: 5, seasonStart: null, seasonEnd: null, name: "Melon");

            await ProcessAsync(product);

            Assert.Equal(0, Reload(product).Available);
            Notifications.Verify(n => n.SendDelayNotification(5, "Melon"), Times.Once());
            Notifications.VerifyNoOtherCalls();
        }

        private async Task ProcessAsync(Product product)
        {
            HttpResponseMessage response = await ProcessOrderAsync(await SeedOrderAsync(product));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }
}

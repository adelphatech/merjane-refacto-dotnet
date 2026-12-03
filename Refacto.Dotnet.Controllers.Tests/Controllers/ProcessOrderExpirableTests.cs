using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Moq;
using Refacto.DotNet.Controllers.Entities;

namespace Refacto.Dotnet.Controllers.Tests.Controllers
{
    /// <summary>EXPIRABLE products (spec R12–R14).</summary>
    [Collection("Sequential")]
    public class ProcessOrderExpirableTests : OrderApiTestBase
    {
        public ProcessOrderExpirableTests(WebApplicationFactory<Program> factory) : base(factory)
        {
        }

        [Fact] // R12
        public async Task NotExpired_InStock_DecrementsAvailable_WithoutNotification()
        {
            Product product = Expirable(available: 30, expiryDate: Today.AddDays(26));

            await ProcessAsync(product);

            Assert.Equal(29, Reload(product).Available);
            Notifications.VerifyNoOtherCalls();
        }

        [Fact] // R13
        public async Task Expired_SendsExpirationNotification_SetsAvailableToZero()
        {
            Product product = Expirable(available: 6, expiryDate: Today.AddDays(-2), name: "Milk");

            await ProcessAsync(product);

            Assert.Equal(0, Reload(product).Available);
            Notifications.Verify(n => n.SendExpirationNotification("Milk", Today.AddDays(-2)), Times.Once());
            Notifications.VerifyNoOtherCalls();
        }

        [Fact] // R12/R13 boundary: a product expiring today is already expired
        public async Task ExpiresToday_IsTreatedAsExpired()
        {
            Product product = Expirable(available: 5, expiryDate: Today, name: "Yogurt");

            await ProcessAsync(product);

            Assert.Equal(0, Reload(product).Available);
            Notifications.Verify(n => n.SendExpirationNotification("Yogurt", Today), Times.Once());
            Notifications.VerifyNoOtherCalls();
        }

        [Fact] // R13 — known issue: out of stock but not expired still gets an expiration notification (intent decision 1a)
        public async Task OutOfStock_NotExpired_SendsExpirationNotification_KnownIssue()
        {
            Product product = Expirable(available: 0, expiryDate: Today.AddDays(10), name: "Butter");

            await ProcessAsync(product);

            Assert.Equal(0, Reload(product).Available);
            Notifications.Verify(n => n.SendExpirationNotification("Butter", Today.AddDays(10)), Times.Once());
            Notifications.VerifyNoOtherCalls();
        }

        [Fact] // R14 — known issue: a missing expiry date crashes the request
        public async Task NoExpiryDate_ReturnsServerError_KnownIssue()
        {
            Product product = Expirable(available: 0, expiryDate: null);

            HttpResponseMessage response = await ProcessOrderAsync(await SeedOrderAsync(product));

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Notifications.VerifyNoOtherCalls();
        }

        private async Task ProcessAsync(Product product)
        {
            HttpResponseMessage response = await ProcessOrderAsync(await SeedOrderAsync(product));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }
}

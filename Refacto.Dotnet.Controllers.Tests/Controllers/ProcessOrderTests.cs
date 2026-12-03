using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Moq;
using Refacto.DotNet.Controllers.Entities;

namespace Refacto.Dotnet.Controllers.Tests.Controllers
{
    /// <summary>Order-level behaviour of POST /orders/{id}/processOrder (spec R1–R4, R15–R17).</summary>
    [Collection("Sequential")]
    public class ProcessOrderTests : OrderApiTestBase
    {
        public ProcessOrderTests(WebApplicationFactory<Program> factory) : base(factory)
        {
        }

        [Fact] // R1, R17
        public async Task ExistingOrder_Returns200WithOrderId()
        {
            long orderId = await SeedOrderAsync(Normal(available: 1, leadTime: 5));

            HttpResponseMessage response = await ProcessOrderAsync(orderId);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(orderId, body.RootElement.GetProperty("id").GetInt64());
        }

        [Fact] // R2, R17 — known issue: kept as-is (intent decision 1f)
        public async Task UnknownOrder_ReturnsServerError_KnownIssue()
        {
            HttpResponseMessage response = await ProcessOrderAsync(orderId: 999);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }

        [Fact] // R3, R16 — the worked example in spec.md
        public async Task MixedOrder_EachProductFollowsItsOwnRule()
        {
            Product usbCable = Normal(available: 30, leadTime: 15, name: "USB Cable");
            Product usbDongle = Normal(available: 0, leadTime: 10, name: "USB Dongle");
            Product butter = Expirable(available: 30, expiryDate: Today.AddDays(26), name: "Butter");
            Product milk = Expirable(available: 6, expiryDate: Today.AddDays(-2), name: "Milk");
            Product watermelon = Seasonal(available: 30, leadTime: 15, seasonStart: Today.AddDays(-2), seasonEnd: Today.AddDays(58), name: "Watermelon");
            Product grapes = Seasonal(available: 30, leadTime: 15, seasonStart: Today.AddDays(180), seasonEnd: Today.AddDays(240), name: "Grapes");
            long orderId = await SeedOrderAsync(usbCable, usbDongle, butter, milk, watermelon, grapes);

            HttpResponseMessage response = await ProcessOrderAsync(orderId);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(29, Reload(usbCable).Available);
            Assert.Equal(0, Reload(usbDongle).Available);
            Assert.Equal(29, Reload(butter).Available);
            Assert.Equal(0, Reload(milk).Available);
            Assert.Equal(29, Reload(watermelon).Available);
            Assert.Equal(30, Reload(grapes).Available);
            Notifications.Verify(n => n.SendDelayNotification(10, "USB Dongle"), Times.Once());
            Notifications.Verify(n => n.SendExpirationNotification("Milk", Today.AddDays(-2)), Times.Once());
            Notifications.Verify(n => n.SendOutOfStockNotification("Grapes"), Times.Once());
            Notifications.VerifyNoOtherCalls();
        }

        [Fact] // R4, R14 — products processed before a crash keep their saved changes
        public async Task CrashMidOrder_KeepsEarlierProductChanges()
        {
            Product processedFirst = Normal(available: 3, leadTime: 5);
            Product crashes = Expirable(available: 3, expiryDate: null);
            long orderId = await SeedOrderAsync(processedFirst, crashes);

            HttpResponseMessage response = await ProcessOrderAsync(orderId);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.Equal(2, Reload(processedFirst).Available);
        }

        [Theory] // R15 — known issue: unknown types are silently skipped (intent decision 1d)
        [InlineData("UNKNOWN")]
        [InlineData("normal")]
        [InlineData(null)]
        public async Task UnknownType_IsIgnored_KnownIssue(string? type)
        {
            Product product = new() { Type = type, Name = "Mystery", Available = 0, LeadTime = 5 };
            long orderId = await SeedOrderAsync(product);

            HttpResponseMessage response = await ProcessOrderAsync(orderId);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(0, Reload(product).Available);
            Assert.Equal(5, Reload(product).LeadTime);
            Notifications.VerifyNoOtherCalls();
        }
    }
}

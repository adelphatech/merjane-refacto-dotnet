using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Moq;
using Refacto.DotNet.Controllers.Entities;

namespace Refacto.Dotnet.Controllers.Tests.Controllers
{
    /// <summary>NORMAL products (spec R5–R7).</summary>
    [Collection("Sequential")]
    public class ProcessOrderNormalTests : OrderApiTestBase
    {
        public ProcessOrderNormalTests(WebApplicationFactory<Program> factory) : base(factory)
        {
        }

        [Fact] // R5
        public async Task InStock_DecrementsAvailable_WithoutNotification()
        {
            Product product = Normal(available: 30, leadTime: 15);

            await ProcessAsync(product);

            Assert.Equal(29, Reload(product).Available);
            Notifications.VerifyNoOtherCalls();
        }

        [Fact] // R6
        public async Task OutOfStock_WithLeadTime_SendsDelayNotification()
        {
            Product product = Normal(available: 0, leadTime: 10, name: "USB Dongle");

            await ProcessAsync(product);

            Product saved = Reload(product);
            Assert.Equal(0, saved.Available);
            Assert.Equal(10, saved.LeadTime);
            Notifications.Verify(n => n.SendDelayNotification(10, "USB Dongle"), Times.Once());
            Notifications.VerifyNoOtherCalls();
        }

        [Fact] // R7 — known issue: no delay is announced (intent decision 1c)
        public async Task OutOfStock_WithoutLeadTime_DoesNothing_KnownIssue()
        {
            Product product = Normal(available: 0, leadTime: 0);

            await ProcessAsync(product);

            Assert.Equal(0, Reload(product).Available);
            Notifications.VerifyNoOtherCalls();
        }

        private async Task ProcessAsync(Product product)
        {
            HttpResponseMessage response = await ProcessOrderAsync(await SeedOrderAsync(product));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }
}

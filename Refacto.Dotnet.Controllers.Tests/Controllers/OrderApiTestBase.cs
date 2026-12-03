using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Refacto.DotNet.Controllers.Database.Context;
using Refacto.DotNet.Controllers.Entities;
using Refacto.DotNet.Controllers.Services;

namespace Refacto.Dotnet.Controllers.Tests.Controllers
{
    /// <summary>
    /// Shared setup for tests that call <c>POST /orders/{id}/processOrder</c> over HTTP.
    /// Each test gets an empty in-memory database and a fresh notification mock.
    /// Requirement numbers (R1–R17) refer to intent/spec.md.
    /// </summary>
    public abstract class OrderApiTestBase : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly WebApplicationFactory<Program> _factory;
        private readonly AppDbContext _context;

        protected Mock<INotificationService> Notifications { get; } = new();

        protected static DateTime Today => DateTime.Today;

        protected OrderApiTestBase(WebApplicationFactory<Program> factory)
        {
            _factory = factory.WithWebHostBuilder(builder =>
            {
                _ = builder.ConfigureServices(services =>
                {
                    ServiceDescriptor? descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
                    if (descriptor != null)
                    {
                        _ = services.Remove(descriptor);
                    }

                    _ = services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase($"InMemoryDbForTesting-{GetType()}"));
                    _ = services.AddScoped(_ => Notifications.Object);
                });
            });

            _context = _factory.Services.CreateScope().ServiceProvider.GetRequiredService<AppDbContext>();
            _ = _context.Database.EnsureDeleted();
            _ = _context.Database.EnsureCreated();
        }

        /// <summary>Saves the products and one order containing them, in the given order.</summary>
        protected async Task<long> SeedOrderAsync(params Product[] products)
        {
            await _context.Products.AddRangeAsync(products);
            Order order = new() { Items = products.ToList() };
            _ = await _context.Orders.AddAsync(order);
            _ = await _context.SaveChangesAsync();
            _context.ChangeTracker.Clear();
            return order.Id;
        }

        protected Task<HttpResponseMessage> ProcessOrderAsync(long orderId)
        {
            return _factory.CreateClient().PostAsync($"/orders/{orderId}/processOrder", null);
        }

        /// <summary>Reads the product's current state from the database.</summary>
        protected Product Reload(Product product)
        {
            _context.ChangeTracker.Clear();
            return _context.Products.AsNoTracking().Single(p => p.Id == product.Id);
        }

        protected static Product Normal(int available, int leadTime, string name = "USB Cable")
        {
            return new Product { Type = "NORMAL", Name = name, Available = available, LeadTime = leadTime };
        }

        protected static Product Seasonal(int available, int leadTime, DateTime? seasonStart, DateTime? seasonEnd, string name = "Watermelon")
        {
            return new Product { Type = "SEASONAL", Name = name, Available = available, LeadTime = leadTime, SeasonStartDate = seasonStart, SeasonEndDate = seasonEnd };
        }

        protected static Product Expirable(int available, DateTime? expiryDate, string name = "Butter")
        {
            return new Product { Type = "EXPIRABLE", Name = name, Available = available, LeadTime = 15, ExpiryDate = expiryDate };
        }
    }
}

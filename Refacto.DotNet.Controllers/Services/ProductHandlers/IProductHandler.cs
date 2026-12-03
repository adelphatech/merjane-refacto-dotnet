using Refacto.DotNet.Controllers.Entities;

namespace Refacto.DotNet.Controllers.Services.ProductHandlers
{
    /// <summary>
    /// Applies the ordering rules of one product type to a product: takes a unit out of stock
    /// or sends the right notification. Handlers change the product but never save it.
    /// </summary>
    public interface IProductHandler
    {
        /// <summary>The <see cref="Product.Type"/> value this handler processes (see <see cref="ProductTypes"/>).</summary>
        string ProductType { get; }

        void Handle(Product product);
    }
}

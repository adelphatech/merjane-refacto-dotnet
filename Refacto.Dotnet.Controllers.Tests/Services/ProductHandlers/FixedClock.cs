using Refacto.DotNet.Controllers.Services;

namespace Refacto.Dotnet.Controllers.Tests.Services.ProductHandlers
{
    /// <summary>A clock stopped at one instant, so date boundaries can be tested exactly.</summary>
    internal sealed class FixedClock : IDateTimeProvider
    {
        /// <summary>2026-06-15 at 14:30: mid-afternoon, so <c>Now</c> and <c>Now.Date</c> differ.</summary>
        public static readonly DateTime DefaultNow = new(2026, 6, 15, 14, 30, 0);

        public FixedClock(DateTime now)
        {
            Now = now;
        }

        public DateTime Now { get; }
    }
}

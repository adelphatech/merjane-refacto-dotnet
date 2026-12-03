namespace Refacto.DotNet.Controllers.Services
{
    /// <summary>The current local time, injectable so date rules can be tested with a fixed clock.</summary>
    public interface IDateTimeProvider
    {
        DateTime Now { get; }
    }
}

namespace Refacto.DotNet.Controllers.Services.Impl
{
    public class SystemDateTimeProvider : IDateTimeProvider
    {
        public DateTime Now => DateTime.Now;
    }
}

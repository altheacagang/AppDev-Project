using System;
using System.Threading.Tasks;

namespace LaGilap.Data
{
    public static class DemoData
    {
        public static Task SeedAsync(IServiceProvider services)
        {
            // Demo data seeding is disabled.
            // Only registered stalls will be created.

            return Task.CompletedTask;
        }
    }
}
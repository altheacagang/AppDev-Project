using LaGilap.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LaGilap.Data
{
    // Development sample data. Only runs when there are no stalls yet.
    public static class DemoData
    {
        public static async Task SeedAsync(IServiceProvider services)
        {
            var db = services.GetRequiredService<ApplicationDbContext>();
            if (await db.Stalls.AnyAsync()) return;

            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            const string email = "owner@lagilap.test";
            var owner = await userManager.FindByEmailAsync(email);
            if (owner == null)
            {
                owner = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    FullName = "Demo Owner"
                };
                var created = await userManager.CreateAsync(owner, "Owner123!");
                if (!created.Succeeded) return;
                await userManager.AddToRoleAsync(owner, "Owner");
            }

            var rice = await GetOrAddCategory(db, "Rice Meals");
            var snacks = await GetOrAddCategory(db, "Snacks");
            var drinks = await GetOrAddCategory(db, "Drinks");

            db.Stalls.AddRange(
                new Stall
                {
                    OwnerId = owner.Id,
                    StallName = "Ate Nena's Sisig Hub",
                    Description = "Sizzling pork sisig and garlic rice combos.",
                    OpenTime = new TimeSpan(7, 0, 0),
                    CloseTime = new TimeSpan(17, 0, 0),
                    Latitude = 14.5995m,
                    Longitude = 121.0110m,
                    Landmark = "Near the Lagoon Amphitheater",
                    Products =
                    {
                        new Product { ProductName = "Pork Sisig with Rice", Price = 75m, Category = rice },
                        new Product { ProductName = "Tofu Sisig with Rice", Price = 60m, Category = rice }
                    }
                },
                new Stall
                {
                    OwnerId = owner.Id,
                    StallName = "Kuya Ben's Coolers & Halo-Halo",
                    Description = "Ube halo-halo, mango shakes and iced gulaman.",
                    OpenTime = new TimeSpan(8, 0, 0),
                    CloseTime = new TimeSpan(18, 0, 0),
                    Latitude = 14.5998m,
                    Longitude = 121.0114m,
                    Landmark = "South Path",
                    Products =
                    {
                        new Product { ProductName = "Ube Halo-Halo", Price = 55m, Category = drinks },
                        new Product { ProductName = "Mango Shake", Price = 45m, Category = drinks }
                    }
                },
                new Stall
                {
                    OwnerId = owner.Id,
                    StallName = "Tita Mari's Merienda Corner",
                    Description = "Turon, lumpiang shanghai and palabok cups.",
                    OpenTime = new TimeSpan(10, 0, 0),
                    CloseTime = new TimeSpan(19, 0, 0),
                    Latitude = 14.5992m,
                    Longitude = 121.0108m,
                    Landmark = "By the covered court",
                    Products =
                    {
                        new Product { ProductName = "Turon (2 pcs)", Price = 25m, Category = snacks },
                        new Product { ProductName = "Lumpiang Shanghai (6 pcs)", Price = 40m, Category = snacks }
                    }
                });

            await db.SaveChangesAsync();
        }

        private static async Task<Category> GetOrAddCategory(ApplicationDbContext db, string name)
        {
            var existing = await db.Categories.FirstOrDefaultAsync(c => c.CategoryName == name);
            if (existing != null) return existing;

            var category = new Category { CategoryName = name };
            db.Categories.Add(category);
            await db.SaveChangesAsync();
            return category;
        }
    }
}
using LaGilap.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LaGilap.Data
{
    public static class DbSeeder
    {
        public static async Task SeedAsync(
            IServiceProvider serviceProvider,
            IConfiguration configuration)
        {
            var roleManager = serviceProvider
                .GetRequiredService<RoleManager<IdentityRole>>();

            var userManager = serviceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var context = serviceProvider
                .GetRequiredService<ApplicationDbContext>();

            string[] roles = { "Student", "Owner", "Admin" };

            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            var email = configuration["SeedAdmin:Email"];
            var password = configuration["SeedAdmin:Password"];

            if (string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException("Admin seed credentials are missing.");
            }

            var admin = await userManager.FindByEmailAsync(email);

            if (admin == null)
            {
                admin = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true
                };

                var result = await userManager.CreateAsync(admin, password);

                if (!result.Succeeded)
                {
                    throw new Exception(
                        string.Join(", ", result.Errors.Select(e => e.Description)));
                }
            }

            if (!await userManager.IsInRoleAsync(admin, "Admin"))
            {
                await userManager.AddToRoleAsync(admin, "Admin");
            }

            // Seed Sample Owner, Categories, Stalls & Menus
            if (!await context.Stalls.AnyAsync())
            {
                var ownerEmail = "owner1@lagilap.com";
                var ownerUser = await userManager.FindByEmailAsync(ownerEmail);
                if (ownerUser == null)
                {
                    ownerUser = new ApplicationUser
                    {
                        UserName = ownerEmail,
                        Email = ownerEmail,
                        EmailConfirmed = true
                    };
                    await userManager.CreateAsync(ownerUser, "Owner123!");
                    await userManager.AddToRoleAsync(ownerUser, "Owner");
                }

                var riceMeals = new Category { CategoryName = "Rice Meals" };
                var snacks = new Category { CategoryName = "Snacks & Street Food" };
                var drinks = new Category { CategoryName = "Drinks" };
                context.Categories.AddRange(riceMeals, snacks, drinks);
                await context.SaveChangesAsync();

                var stall1 = new Stall
                {
                    OwnerId = ownerUser.Id,
                    StallName = "Ate Beth's Sisig & Rice Meals",
                    Description = "Budget-friendly sizzling meals and silog combos at PUP Lagoon.",
                    OpenTime = new TimeSpan(7, 0, 0),
                    CloseTime = new TimeSpan(19, 0, 0),
                    Latitude = 14.5979m,
                    Longitude = 121.0108m,
                    Landmark = "Near Lagoon Entrance / Amphitheater",
                    IsActive = true,
                    Products = new List<Product>
                    {
                        new Product
                        {
                            CategoryId = riceMeals.CategoryId,
                            ProductName = "Pork Sisig with Rice",
                            Description = "Crispy pork sisig topped with egg and calamansi.",
                            Price = 65.00m,
                            IsAvailable = true
                        },
                        new Product
                        {
                            CategoryId = riceMeals.CategoryId,
                            ProductName = "Chicken Pastil with Egg",
                            Description = "Shredded chicken adobo flakes over steamed rice.",
                            Price = 55.00m,
                            IsAvailable = true
                        },
                        new Product
                        {
                            CategoryId = drinks.CategoryId,
                            ProductName = "House Blend Iced Tea (16oz)",
                            Description = "Cold lemon iced tea.",
                            Price = 20.00m,
                            IsAvailable = true
                        }
                    }
                };

                var stall2 = new Stall
                {
                    OwnerId = ownerUser.Id,
                    StallName = "Lagoon Siomai & Shawarma",
                    Description = "Quick snacks and wraps between classes.",
                    OpenTime = new TimeSpan(8, 0, 0),
                    CloseTime = new TimeSpan(18, 30, 0),
                    Latitude = 14.5982m,
                    Longitude = 121.0112m,
                    Landmark = "Middle Lagoon Pathway",
                    IsActive = true,
                    Products = new List<Product>
                    {
                        new Product
                        {
                            CategoryId = snacks.CategoryId,
                            ProductName = "4pcs Beef Siomai with Rice",
                            Description = "Steamed beef siomai with chili garlic and toyomansi.",
                            Price = 50.00m,
                            IsAvailable = true
                        },
                        new Product
                        {
                            CategoryId = snacks.CategoryId,
                            ProductName = "All-Meat Beef Shawarma",
                            Description = "Grilled spiced beef with garlic sauce in pita bread.",
                            Price = 70.00m,
                            IsAvailable = true
                        }
                    }
                };

                context.Stalls.AddRange(stall1, stall2);
                await context.SaveChangesAsync();
            }
        }
    }
}
using System.Security.Claims;
using LaGilap.Data;
using LaGilap.Models;
using LaGilap.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaGilap.Controllers
{
    [Authorize(Roles = "Owner,Admin")]
    public class OwnerController : Controller
    {
        private readonly ApplicationDbContext _context;

        public OwnerController(ApplicationDbContext context)
        {
            _context = context;
        }

        public override async Task OnActionExecutionAsync(
            Microsoft.AspNetCore.Mvc.Filters.ActionExecutingContext context,
            Microsoft.AspNetCore.Mvc.Filters.ActionExecutionDelegate next)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (User.IsInRole("Owner") && await _context.Stalls.AnyAsync(
                s => s.OwnerId == userId && s.IsStudentLatag))
            {
                var verification = await _context.StudentVerifications.AsNoTracking()
                    .Where(v => v.UserId == userId)
                    .OrderByDescending(v => v.SubmittedAt)
                    .ThenByDescending(v => v.VerificationId)
                    .FirstOrDefaultAsync();
                if (verification?.Status != VerificationStatus.Approved)
                {
                    context.Result = RedirectToAction("Verification", "Account");
                    return;
                }
            }
            await base.OnActionExecutionAsync(context, next);
        }

        // Keep product-backed marketplace posts in sync.
        private async Task SyncLatagProductAsync(Product product, Stall stall)
        {
            if (!stall.IsStudentLatag) return;
            var posts = await _context.Latags.Where(l =>
                l.ProductId == product.ProductId && l.StallId == stall.StallId).ToListAsync();
            if (!product.IsAvailable)
            {
                _context.Latags.RemoveRange(posts);
                return;
            }
            var post = posts.FirstOrDefault();
            if (post == null)
            {
                post = new Latag { StallId = stall.StallId,
                    PostedById = stall.OwnerId, Product = product,
                    CreatedAt = DateTime.UtcNow };
                _context.Latags.Add(post);
            }
            post.Title = product.ProductName;
            post.Description = product.Description;
            post.Price = product.Price;
            post.ExpiresAt = null;
        }

        private async Task<Stall> GetOrCreateCurrentOwnerStallAsync()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? string.Empty;

            var stall = await _context.Stalls
                .Include(s => s.Products)
                .Where(s => s.OwnerId == userId)
                .OrderByDescending(s => s.StallNumber.HasValue)
                .ThenBy(s => s.StallId)
                .FirstOrDefaultAsync();

            if (stall != null)
            {
                return stall;
            }

            // Create a stall for the current owner only.

            stall = new Stall
            {
                OwnerId = userId,
                StallName = "Lagoon Seller Stall",
                Description = "Fresh student and Lagoon food offerings.",
                OpenTime = new TimeSpan(8, 0, 0),
                CloseTime = new TimeSpan(18, 0, 0),
                Landmark = "East Walkway",
                Latitude = 14.5979m,
                Longitude = 121.0108m,
                IsActive = true
            };

            _context.Stalls.Add(stall);
            await _context.SaveChangesAsync();

            return stall;
        }

        // Individual product pictures (separate from stall pictures).
        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "Owner")]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<IActionResult> UploadProductImage(int productId, IFormFile? productPicture)
        {
            var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(ownerId)) return Challenge();

            var product = await _context.Products.FirstOrDefaultAsync(p =>
                p.ProductId == productId && p.Stall != null && p.Stall.OwnerId == ownerId);
            if (product == null) return NotFound();

            if (productPicture == null || productPicture.Length == 0 ||
                productPicture.Length > 5 * 1024 * 1024)
            {
                TempData["Error"] = "Please select a picture up to 5 MB.";
                return RedirectToAction(nameof(Index));
            }

            using var stream = new MemoryStream();
            await productPicture.CopyToAsync(stream);
            var data = stream.ToArray();
            var contentType = GetStallImageContentType(data,
                Path.GetExtension(productPicture.FileName).ToLowerInvariant());
            if (contentType == null)
            {
                TempData["Error"] = "Please upload a valid JPG, JPEG, PNG, or WEBP picture.";
                return RedirectToAction(nameof(Index));
            }

            var image = await _context.ProductImages.FindAsync(productId);
            if (image == null)
            {
                _context.ProductImages.Add(new ProductImage
                {
                    ProductId = productId,
                    Data = data,
                    ContentType = contentType
                });
            }
            else
            {
                image.Data = data;
                image.ContentType = contentType;
            }
            await _context.SaveChangesAsync();
            TempData["StatusMessage"] = "Product picture saved successfully!";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "Owner")]
        public async Task<IActionResult> RemoveProductImage(int productId)
        {
            var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(ownerId)) return Challenge();
            var image = await _context.ProductImages.FirstOrDefaultAsync(i =>
                i.ProductId == productId && i.Product != null &&
                i.Product.Stall != null && i.Product.Stall.OwnerId == ownerId);
            if (image == null) return NotFound();
            _context.ProductImages.Remove(image);
            await _context.SaveChangesAsync();
            TempData["StatusMessage"] = "Product picture removed successfully!";
            return RedirectToAction(nameof(Index));
        }

        // STALL PICTURE UPLOAD
        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "Owner")]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<IActionResult> UploadStallImage(IFormFile? stallPicture)
        {
            var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(ownerId)) return Challenge();

            var stall = await _context.Stalls
                .FirstOrDefaultAsync(s => s.OwnerId == ownerId);
            if (stall == null) return NotFound();

            if (stallPicture == null || stallPicture.Length == 0)
            {
                TempData["Error"] = "Please select a picture.";
                return RedirectToAction(nameof(Index));
            }
            if (stallPicture.Length > 5 * 1024 * 1024)
            {
                TempData["Error"] = "Picture must not exceed 5 MB.";
                return RedirectToAction(nameof(Index));
            }

            var extension = Path.GetExtension(stallPicture.FileName).ToLowerInvariant();
            using var memoryStream = new MemoryStream();
            await stallPicture.CopyToAsync(memoryStream);
            var data = memoryStream.ToArray();
            var contentType = GetStallImageContentType(data, extension);
            if (contentType == null)
            {
                TempData["Error"] = "Please upload a valid JPG, JPEG, PNG, or WEBP picture.";
                return RedirectToAction(nameof(Index));
            }

            var existingImage = await _context.StallImages
                .FirstOrDefaultAsync(i => i.StallId == stall.StallId);
            if (existingImage == null)
            {
                _context.StallImages.Add(new StallImage
                {
                    StallId = stall.StallId,
                    Data = data,
                    ContentType = contentType
                });
            }
            else
            {
                existingImage.Data = data;
                existingImage.ContentType = contentType;
            }
            await _context.SaveChangesAsync();
            TempData["StatusMessage"] = "Stall picture saved successfully!";
            return RedirectToAction(nameof(Index));
        }

        private static string? GetStallImageContentType(byte[] data, string extension)
        {
            if ((extension == ".jpg" || extension == ".jpeg") && data.Length >= 3
                && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
                return "image/jpeg";

            if (extension == ".png" && data.Length >= 8
                && data.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
                return "image/png";

            if (extension == ".webp" && data.Length >= 12
                && data[0] == 0x52 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x46
                && data[8] == 0x57 && data[9] == 0x45 && data[10] == 0x42 && data[11] == 0x50)
                return "image/webp";

            return null;
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "Owner")]
        public async Task<IActionResult> RemoveStallImage()
        {
            var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(ownerId)) return Challenge();

            var stall = await _context.Stalls.FirstOrDefaultAsync(s => s.OwnerId == ownerId);
            if (stall == null) return NotFound();
            var image = await _context.StallImages.FirstOrDefaultAsync(i => i.StallId == stall.StallId);
            if (image != null)
            {
                _context.StallImages.Remove(image);
                await _context.SaveChangesAsync();
            }
            TempData["StatusMessage"] = "Stall picture removed successfully!";
            return RedirectToAction(nameof(Index));
        }

        // Mask the reviewer's name when anonymous mode is selected.

        private static string MaskName(string fullName)
        {
            return string.Join(" ",
                fullName.Trim()
                    .ToUpperInvariant()
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Select(word => word.Length <= 2
                        ? new string('*', word.Length)
                        : $"{word[0]}{new string('*', word.Length - 2)}{word[^1]}"));
        }

        public async Task<IActionResult> Index()
        {
            var stall = await GetOrCreateCurrentOwnerStallAsync();

            var products = await _context.Products
                .Where(p => p.StallId == stall.StallId)
                .OrderBy(p => p.ProductId)
                .ToListAsync();

            if (stall.IsStudentLatag)
            {
                foreach (var product in products)
                    await SyncLatagProductAsync(product, stall);
                await _context.SaveChangesAsync();
            }

            ViewBag.Stall = stall;
            ViewBag.Products = products;
            ViewBag.ProductImageIds = await _context.ProductImages.AsNoTracking()
                .Where(i => i.Product != null && i.Product.StallId == stall.StallId)
                .Select(i => i.ProductId).ToListAsync();

            // Only orders from stalls owned by the current user.

            var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? string.Empty;

            var ownerOrders = _context.Orders
                .AsNoTracking()
                .Include(o => o.Stall)
                .Include(o => o.Student)
                .Include(o => o.Items)
                    .ThenInclude(i => i.Product)
                .Where(o => o.Stall!.OwnerId == ownerId);

            // Active orders.

            ViewBag.ActiveOrders = await ownerOrders
                .Where(o => o.Status == OrderStatus.Confirmed
                         || o.Status == OrderStatus.Preparing
                         || o.Status == OrderStatus.ReadyForPickup)
                .OrderBy(o => o.PickupTime)
                .ToListAsync();

            // Finished orders.

            ViewBag.FinishedOrders = await ownerOrders
                .Where(o => o.Status == OrderStatus.Completed
                         || o.Status == OrderStatus.Rejected
                         || o.Status == OrderStatus.Cancelled
                         || o.Status == OrderStatus.NoShow)
                .OrderByDescending(o => o.CreatedAt)
                .Take(5)
                .ToListAsync();

            // FR-012 and FR-013: Actual Student Reviews.

            var reviews = await _context.Reviews
                .AsNoTracking()
                .Where(r => r.StallId == stall.StallId
                         && r.Stall!.OwnerId == ownerId
                         && r.Order!.Status == OrderStatus.Completed)
                .OrderByDescending(r => r.CreatedAt)
                .ThenByDescending(r => r.ReviewId)
                .ToListAsync();

            // Retrieve reviewer names from the database.

            var reviewNames = await _context.Reviews
                .AsNoTracking()
                .Where(r => r.StallId == stall.StallId
                         && r.Stall!.OwnerId == ownerId
                         && r.Order!.Status == OrderStatus.Completed)
                .Select(r => new
                {
                    r.ReviewId,
                    r.IsAnonymous,
                    FullName = r.Student != null
                        ? r.Student.FullName
                        : "Student"
                })
                .ToListAsync();

            var reviewerNames = new Dictionary<int, string>();

            foreach (var review in reviewNames)
            {
                var fullName = string.IsNullOrWhiteSpace(review.FullName)
                    ? "Student"
                    : review.FullName.Trim().ToUpperInvariant();

                reviewerNames[review.ReviewId] = review.IsAnonymous
                    ? MaskName(fullName)
                    : fullName;
            }

            ViewBag.StudentReviews = reviews;
            ViewBag.ReviewerNames = reviewerNames;
            ViewBag.TotalReviews = reviews.Count;

            ViewBag.AverageRating = reviews.Any()
                ? reviews.Average(r => r.Rating)
                : 0.0;

            ViewBag.RatingBreakdown = Enumerable.Range(1, 5)
                .ToDictionary(
                    star => star,
                    star => reviews.Count(r => r.Rating == star));

            return View();
        }

        [HttpGet]
        public async Task<IActionResult> StallInfo()
        {
            var stall = await GetOrCreateCurrentOwnerStallAsync();

            return View(stall);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveStallInfo(
            string StallName,
            string? Landmark,
            string? Description,
            TimeSpan? OpenTime,
            TimeSpan? CloseTime)
        {
            var stall = await GetOrCreateCurrentOwnerStallAsync();

            if (!string.IsNullOrWhiteSpace(StallName))
            {
                stall.StallName = StallName.Trim();
            }

            stall.Landmark = string.IsNullOrWhiteSpace(Landmark)
                ? stall.Landmark
                : Landmark.Trim();

            stall.Description = Description?.Trim();

            stall.OpenTime = OpenTime ?? stall.OpenTime;
            stall.CloseTime = CloseTime ?? stall.CloseTime;

            await _context.SaveChangesAsync();

            TempData["StatusMessage"] =
                $@"Saved ""{stall.StallName}"" ({stall.Landmark ?? "Lagoon"}).";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateMapPin(int? x, int? y)
        {
            var stall = await GetOrCreateCurrentOwnerStallAsync();

            // Numbered stalls use their fixed physical map slots.
            if (!stall.IsStudentLatag)
            {
                TempData["Error"] =
                    "Only Student Latag sellers can pin a location. Food stalls use their assigned stall number.";
                return RedirectToAction(nameof(Index));
            }

            if (x is null || y is null)
            {
                TempData["Error"] = "Please click a spot on the Lagoon map first.";
                return RedirectToAction(nameof(Index));
            }

            stall.Longitude = LagoonPins.ToLongitude(x.Value);
            stall.Latitude = LagoonPins.ToLatitude(y.Value);

            await _context.SaveChangesAsync();

            TempData["StatusMessage"] =
                "Your Latag location is saved and now appears on the Lagoon Map.";

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> CreateMenu()
        {
            var stall = await GetOrCreateCurrentOwnerStallAsync();

            return View(new Product
            {
                StallId = stall.StallId,
                IsAvailable = true
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateMenu(
            string ProductName,
            string? Description,
            decimal Price,
            bool IsAvailable = true,
            int? CategoryId = null)
        {
            var stall = await GetOrCreateCurrentOwnerStallAsync();

            if (string.IsNullOrWhiteSpace(ProductName) || Price < 0.1m)
            {
                TempData["StatusMessage"] =
                    "Please provide a valid product name and price (at least ₱0.10).";

                return RedirectToAction(nameof(Index));
            }

            var product = new Product
            {
                StallId = stall.StallId,
                CategoryId = CategoryId,
                ProductName = ProductName.Trim(),
                Description = string.IsNullOrWhiteSpace(Description)
                    ? null
                    : Description.Trim(),
                Price = Price,
                IsAvailable = IsAvailable
            };

            _context.Products.Add(product);
            if (stall.IsStudentLatag)
            {
                if (product.IsAvailable)
                    _context.Latags.Add(new Latag
                    {
                        StallId = stall.StallId, PostedById = stall.OwnerId,
                        Product = product, Title = product.ProductName,
                        Description = product.Description, Price = product.Price,
                        CreatedAt = DateTime.UtcNow, ExpiresAt = null
                    });
            }
            await _context.SaveChangesAsync();

            TempData["StatusMessage"] =
                $@"Added ""{product.ProductName}"" (₱{product.Price:0.00}) to {stall.StallName}.";

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> EditMenu(int id)
        {
            var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.ProductId == id
                                       && p.Stall!.OwnerId == ownerId);

            if (product == null)
            {
                return NotFound();
            }

            return View(product);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> EditMenu(
            int ProductId,
            string ProductName,
            string? Description,
            decimal Price,
            bool IsAvailable)
        {
            var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.ProductId == ProductId
                                       && p.Stall!.OwnerId == ownerId);

            if (product == null)
            {
                return NotFound();
            }

            if (!string.IsNullOrWhiteSpace(ProductName))
            {
                product.ProductName = ProductName.Trim();
            }

            product.Description = string.IsNullOrWhiteSpace(Description)
                ? null
                : Description.Trim();

            if (Price >= 0.1m)
            {
                product.Price = Price;
            }

            product.IsAvailable = IsAvailable;
            var stall = await _context.Stalls.FirstAsync(s => s.StallId == product.StallId);
            await SyncLatagProductAsync(product, stall);
            await _context.SaveChangesAsync();

            TempData["StatusMessage"] =
                $@"Updated ""{product.ProductName}"" (₱{product.Price:0.00}).";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteMenu(int id)
        {
            var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.ProductId == id
                                       && p.Stall!.OwnerId == ownerId);

            if (product == null)
            {
                return NotFound();
            }

            var linkedPosts = await _context.Latags
                .Where(l => l.ProductId == product.ProductId && l.StallId == product.StallId)
                .ToListAsync();
            _context.Latags.RemoveRange(linkedPosts);
            _context.Products.Remove(product);

            await _context.SaveChangesAsync();

            TempData["StatusMessage"] =
                $@"Removed ""{product.ProductName}"" from menu.";

            return RedirectToAction(nameof(Index));
        }

        // FR-024: Order Completion.
        // Owner confirms cash received and marks order completed.

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkCompleted(
            int orderId,
            bool cashReceived = false,
            string? returnUrl = null)
        {
            var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var order = await _context.Orders
                .Include(o => o.Stall)
                .FirstOrDefaultAsync(o => o.OrderId == orderId
                                       && o.Stall != null
                                       && o.Stall.OwnerId == ownerId);

            if (order == null)
            {
                return NotFound();
            }

            var redirectUrl = Url.IsLocalUrl(returnUrl)
                ? returnUrl!
                : Url.Action(nameof(Index))!;

            if (order.Status != OrderStatus.ReadyForPickup)
            {
                TempData["Error"] =
                    "Only orders that are Ready for Pickup can be marked as paid and completed.";

                return LocalRedirect(redirectUrl);
            }

            if (!cashReceived)
            {
                TempData["Error"] =
                    "Please confirm that cash was received before completing the order.";

                return LocalRedirect(redirectUrl);
            }

            order.IsPaid = true;
            order.PaidAt = DateTime.UtcNow;
            order.Status = OrderStatus.Completed;

            await _context.SaveChangesAsync();

            TempData["Success"] =
                $"Order #{order.OrderId} marked as Paid and Completed.";

            return LocalRedirect(redirectUrl);
        }

        // Move an order to its next valid status.

        private async Task<IActionResult> ChangeStatusAsync(
            int orderId,
            OrderStatus from,
            OrderStatus to,
            string doneText)
        {
            var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? string.Empty;

            var changed = await _context.Orders
                .Where(o => o.OrderId == orderId
                         && o.Stall!.OwnerId == ownerId
                         && o.Status == from)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, to));

            if (changed == 1)
            {
                TempData["Success"] =
                    $"Order #{orderId} {doneText}";
            }
            else
            {
                TempData["Error"] =
                    $"Order #{orderId} could not be updated. It may have been cancelled or already changed.";
            }

            return RedirectToAction(nameof(Index));
        }

        // Owner accepts an incoming order.

        [HttpPost, ValidateAntiForgeryToken]
        public Task<IActionResult> AcceptOrder(int orderId)
        {
            return ChangeStatusAsync(
                orderId,
                OrderStatus.Confirmed,
                OrderStatus.Preparing,
                "accepted. It is now being prepared.");
        }

        // Owner rejects an incoming order.

        [HttpPost, ValidateAntiForgeryToken]
        public Task<IActionResult> RejectOrder(int orderId)
        {
            return ChangeStatusAsync(
                orderId,
                OrderStatus.Confirmed,
                OrderStatus.Rejected,
                "was rejected.");
        }

        // Owner marks the order as ready for pickup.

        [HttpPost, ValidateAntiForgeryToken]
        public Task<IActionResult> MarkReady(int orderId)
        {
            return ChangeStatusAsync(
                orderId,
                OrderStatus.Preparing,
                OrderStatus.ReadyForPickup,
                "is ready for pickup.");
        }

        // Owner marks an order as no-show after pickup time.

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkNoShow(int orderId)
        {
            var now = PickupSlots.ManilaNow();

            var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var tooEarly = await _context.Orders
                .AnyAsync(o => o.OrderId == orderId
                            && o.Stall!.OwnerId == ownerId
                            && o.PickupTime > now);

            if (tooEarly)
            {
                TempData["Error"] =
                    "You can only mark a no-show after the pickup time has passed.";

                return RedirectToAction(nameof(Index));
            }

            return await ChangeStatusAsync(
                orderId,
                OrderStatus.ReadyForPickup,
                OrderStatus.NoShow,
                "was marked as a no-show.");
        }
    }
}

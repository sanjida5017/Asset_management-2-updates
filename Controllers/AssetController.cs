using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AssetManagement.Data;
using AssetManagement.DataModel;
using Microsoft.AspNetCore.SignalR;
using AssetManagement.Hubs;
using AssetManagement.Services;

namespace AssetManagement.Controllers
{
    [Authorize]
    public class AssetController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IHubContext<NotificationHub> _hubContext;
        private readonly NotificationService _notificationService;
        private readonly AssetHistoryService _assetHistoryService;
        private const int DefaultPageSize = 10;

        public AssetController(ApplicationDbContext context, IHubContext<NotificationHub> hubContext, NotificationService notificationService, AssetHistoryService assetHistoryService)
        {
            _context = context;
            _hubContext = hubContext;
            _notificationService = notificationService;
            _assetHistoryService = assetHistoryService;
        }

        // GET: /Asset
        // Supports: page (1-based), pageSize, sortBy, sortDir (asc/desc), q (search)
        public async Task<IActionResult> Index(
            int page = 1,
            int pageSize = DefaultPageSize,
            string sortBy = "Category",
            string sortDir = "asc",
            string q = "")
        {
            if (page <= 0) page = 1;
            if (pageSize <= 0) pageSize = DefaultPageSize;

            IQueryable<Asset> query = _context.Assets.Where(a => a.IsActive);

            if (!string.IsNullOrWhiteSpace(q))
            {
                var search = q.Trim().ToLower();
                query = query.Where(a =>
                    (a.Category ?? "").ToLower().Contains(search) ||
                    (a.Brand ?? "").ToLower().Contains(search) ||
                    (a.Model ?? "").ToLower().Contains(search) ||
                    (a.Supplier ?? "").ToLower().Contains(search) ||
                    (a.PurchaseOrderNo ?? "").ToLower().Contains(search)
                );
                ViewData["q"] = q;
            }

            bool ascending = string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);
            ViewData["sortBy"] = sortBy;
            ViewData["sortDir"] = sortDir;

            query = sortBy switch
            {
                "Brand" => ascending ? query.OrderBy(a => a.Brand) : query.OrderByDescending(a => a.Brand),
                "Model" => ascending ? query.OrderBy(a => a.Model) : query.OrderByDescending(a => a.Model),
                "PurchaseDate" => ascending ? query.OrderBy(a => a.PurchaseDate) : query.OrderByDescending(a => a.PurchaseDate),
                "Supplier" => ascending ? query.OrderBy(a => a.Supplier) : query.OrderByDescending(a => a.Status),
                "Status" => ascending ? query.OrderBy(a => a.Status) : query.OrderByDescending(a => a.Status),
                "Quantity" => ascending ? query.OrderBy(a => a.Quantity) : query.OrderByDescending(a => a.Quantity),
                _ => ascending ? query.OrderBy(a => a.Category) : query.OrderByDescending(a => a.Category),
            };

            var totalCount = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            if (page > totalPages && totalPages > 0) page = totalPages;

            var items = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewData["Page"] = page;
            ViewData["PageSize"] = pageSize;
            ViewData["TotalCount"] = totalCount;
            ViewData["TotalPages"] = totalPages;

            return View(items);
        }

        // GET: /Asset/Create
        public async Task<IActionResult> Create()
        {
            ViewBag.Categories = await _context.Categories.ToListAsync();
            ViewBag.Suppliers = await _context.Assets
                .Select(a => a.Supplier)
                .Where(s => !string.IsNullOrEmpty(s))
                .Distinct()
                .OrderBy(s => s)
                .ToListAsync();
            ViewBag.Brands = await _context.Assets
                .Select(a => a.Brand)
                .Where(b => !string.IsNullOrEmpty(b))
                .Distinct()
                .OrderBy(b => b)
                .ToListAsync();

            var asset = new Asset
            {
                AssetCode = GenerateAssetCode()
            };
            return View(asset);
        }

        private string GenerateAssetCode()
        {
            return $"AST-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString().Substring(0, 8).ToUpper()}";
        }

        // POST: /Asset/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Asset asset)
        {
            if (ModelState.IsValid)
            {
                // Ensure AssetCode is set if missing (though it should be from form)
                if (string.IsNullOrEmpty(asset.AssetCode))
                {
                    asset.AssetCode = GenerateAssetCode();
                }

                // Check for uniqueness of AssetCode
                if (await _context.Assets.AnyAsync(a => a.AssetCode == asset.AssetCode))
                {
                    ModelState.AddModelError("AssetCode", "Asset ID must be unique. Please try again.");
                     ViewBag.Categories = await _context.Categories.ToListAsync();
                     ViewBag.Suppliers = await _context.Assets.Select(a => a.Supplier).Where(s => !string.IsNullOrEmpty(s)).Distinct().OrderBy(s => s).ToListAsync();
                     ViewBag.Brands = await _context.Assets.Select(a => a.Brand).Where(b => !string.IsNullOrEmpty(b)).Distinct().OrderBy(b => b).ToListAsync();
                    return View(asset);
                }

                // Normalize Brand and Supplier casing
                if (!string.IsNullOrEmpty(asset.Brand))
                {
                    var existingBrand = await _context.Assets
                        .Where(a => a.Brand!.ToLower() == asset.Brand.ToLower())
                        .Select(a => a.Brand)
                        .FirstOrDefaultAsync();
                    if (existingBrand != null) asset.Brand = existingBrand;
                }

                if (!string.IsNullOrEmpty(asset.Supplier))
                {
                    var existingSupplier = await _context.Assets
                        .Where(a => a.Supplier!.ToLower() == asset.Supplier.ToLower())
                        .Select(a => a.Supplier)
                        .FirstOrDefaultAsync();
                    if (existingSupplier != null) asset.Supplier = existingSupplier;
                }

                asset.AssetId = Guid.NewGuid();
                asset.IsActive = true;
                asset.Status = "Available";

                _context.Assets.Add(asset);
                await _context.SaveChangesAsync();

                await _assetHistoryService.LogHistoryAsync(asset.AssetId, "Created", "Asset created", User.Identity?.Name);

                await _notificationService.CreateNotification($"A new asset has been created: {asset.Brand} {asset.Model}", "Create", "Asset");
                await _hubContext.Clients.All.SendAsync("ReceiveMessage", "System", $"A new asset has been created: {asset.Brand} {asset.Model}");

                return RedirectToAction(nameof(Index));
            }
            ViewBag.Categories = await _context.Categories.ToListAsync();
            return View(asset);
        }

        // GET: /Asset/Edit/{id}
        public async Task<IActionResult> Edit(Guid? id)
        {
            if (id == null || id == Guid.Empty)
                return BadRequest();

            var asset = await _context.Assets.FindAsync(id.Value);
            if (asset == null || !asset.IsActive)
                return NotFound();

            ViewBag.Categories = await _context.Categories.ToListAsync();
             ViewBag.Suppliers = await _context.Assets
                .Select(a => a.Supplier)
                .Where(s => !string.IsNullOrEmpty(s))
                .Distinct()
                .OrderBy(s => s)
                .ToListAsync();
            ViewBag.Brands = await _context.Assets
                .Select(a => a.Brand)
                .Where(b => !string.IsNullOrEmpty(b))
                .Distinct()
                .OrderBy(b => b)
                .ToListAsync();
            return View(asset);
        }

        // POST: /Asset/Edit/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Guid id, Asset asset)
        {
            if (id != asset.AssetId)
                return BadRequest();

            if (ModelState.IsValid)
            {
                var existing = await _context.Assets.FindAsync(id);
                if (existing == null)
                    return NotFound();

                if (!existing.IsActive)
                {
                    ModelState.AddModelError(string.Empty, "Cannot edit an inactive asset.");
                    ViewBag.Categories = await _context.Categories.ToListAsync();
                    return View(existing);
                }

                // Normalize Brand and Supplier casing
                if (!string.IsNullOrEmpty(asset.Brand))
                {
                    var existingBrand = await _context.Assets
                        .Where(a => a.Brand!.ToLower() == asset.Brand.ToLower())
                        .Select(a => a.Brand)
                        .FirstOrDefaultAsync();
                    if (existingBrand != null) asset.Brand = existingBrand;
                }

                if (!string.IsNullOrEmpty(asset.Supplier))
                {
                    var existingSupplier = await _context.Assets
                        .Where(a => a.Supplier!.ToLower() == asset.Supplier.ToLower())
                        .Select(a => a.Supplier)
                        .FirstOrDefaultAsync();
                    if (existingSupplier != null) asset.Supplier = existingSupplier;
                }

                existing.Category = asset.Category;
                existing.Brand = asset.Brand;
                existing.Model = asset.Model;
                existing.PurchaseDate = asset.PurchaseDate;
                existing.PurchaseOrderNo = asset.PurchaseOrderNo;
                existing.Supplier = asset.Supplier;
                existing.PurchasePrice = asset.PurchasePrice;
                existing.WarrantyEndDate = asset.WarrantyEndDate;
                existing.Quantity = asset.Quantity;
                existing.Status = asset.Status;
                existing.Notes = asset.Notes;
                existing.IsActive = asset.IsActive;

                try
                {
                    await _context.SaveChangesAsync();
                    
                    await _assetHistoryService.LogHistoryAsync(asset.AssetId, "Updated", "Asset details updated", User.Identity?.Name);

                    await _notificationService.CreateNotification($"An asset has been updated: {asset.Brand} {asset.Model}", "Update", "Asset");
                    await _hubContext.Clients.All.SendAsync("ReceiveMessage", "System", $"An asset has been updated: {asset.Brand} {asset.Model}");
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!await _context.Assets.AnyAsync(a => a.AssetId == id))
                        return NotFound();
                    throw;
                }
            }
            ViewBag.Categories = await _context.Categories.ToListAsync();
            return View(asset);
        }

        // GET: /Asset/Details/{id}
        public async Task<IActionResult> Details(Guid? id)
        {
            if (id == null || id == Guid.Empty)
                return BadRequest();

            var asset = await _context.Assets
                .Where(a => a.AssetId == id.Value)
                .FirstOrDefaultAsync();

            if (asset == null)
                return NotFound();

            ViewBag.History = await _context.AssetHistories
                .Where(h => h.AssetId == id.Value)
                .OrderByDescending(h => h.Date)
                .ToListAsync();

            return View(asset);
        }

        // GET: /Asset/Delete/{id}
        public async Task<IActionResult> Delete(Guid? id)
        {
            if (id == null || id == Guid.Empty)
                return BadRequest();

            var asset = await _context.Assets
                .Where(a => a.AssetId == id.Value)
                .FirstOrDefaultAsync();

            if (asset == null)
                return NotFound();

            return View(asset);
        }

        // POST: /Asset/Delete/{id}  (soft by default; accepts deleteType = "hard")
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(Guid id, string deleteType = "soft")
        {
            var asset = await _context.Assets.FindAsync(id);
            if (asset == null)
                return NotFound();

            // Validation: Assets cannot be deleted if their status is Assigned
            if (string.Equals(asset.Status, "Assigned", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(string.Empty, "Assets cannot be deleted if their status is Assigned.");
                return View("Delete", asset);
            }

            if (string.Equals(deleteType, "hard", StringComparison.OrdinalIgnoreCase))
            {
                _context.Assets.Remove(asset);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            else
            {
                asset.IsActive = false;
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: /Asset/HardDelete/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> HardDelete(Guid id)
        {
            var asset = await _context.Assets.FindAsync(id);
            if (asset == null)
                return NotFound();

            _context.Assets.Remove(asset);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Asset permanently deleted.";
            return RedirectToAction(nameof(Index));
        }

        // POST: /Asset/ClearAll
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ClearAll()
        {
            var allAssets = await _context.Assets.ToListAsync();
            _context.Assets.RemoveRange(allAssets);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "All assets have been cleared.";
            return RedirectToAction(nameof(Index));
        }
    }
}

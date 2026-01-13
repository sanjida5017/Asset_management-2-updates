using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AssetManagement.Data;
using AssetManagement.Models;
using System.Globalization;

namespace AssetManagement.Controllers
{
    [Authorize]
    public class ReportsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ReportsController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(string filterType = "Monthly", DateTime? startDate = null, DateTime? endDate = null)
        {
            var now = DateTime.Now;
            var vm = new ReportsViewModel
            {
                FilterType = filterType
            };

            // 1. Determine Date Range
            if (startDate.HasValue && endDate.HasValue)
            {
                vm.StartDate = startDate.Value;
                vm.EndDate = endDate.Value;
                vm.FilterType = "Custom";
            }
            else
            {
                if (filterType == "Monthly")
                {
                    vm.StartDate = new DateTime(now.Year, now.Month, 1);
                    vm.EndDate = vm.StartDate.AddMonths(1).AddDays(-1);
                }
                else if (filterType == "Yearly")
                {
                    vm.StartDate = new DateTime(now.Year, 1, 1);
                    vm.EndDate = new DateTime(now.Year, 12, 31);
                }
                else // Default to Monthly if unknown
                {
                     vm.StartDate = new DateTime(now.Year, now.Month, 1);
                     vm.EndDate = vm.StartDate.AddMonths(1).AddDays(-1);
                     vm.FilterType = "Monthly";
                }
            }

            // 2. Fetch Data
            // Key Metrics (Snapshot currently, regardless of date range usually, but depends on requirement.
            // Often "Total Assets" is current total. "Purchased in period" would be filtered.)
            // Let's make "Total" be all-time, but charts be filtered.
            
            vm.TotalAssets = await _context.Assets.CountAsync(a => a.IsActive);
            vm.TotalEmployees = await _context.Employees.CountAsync(e => e.IsActive);
            vm.AssignedAssets = await _context.Assets.CountAsync(a => a.IsActive && a.Status == "Assigned");
            vm.TotalAssetValue = await _context.Assets.Where(a => a.IsActive).SumAsync(a => a.PurchasePrice ?? 0);

            // Charts: Assets by Category (All time)
            vm.AssetsByCategory = await _context.Assets
                .GroupBy(a => a.Category)
                .Select(g => new ChartData { Label = g.Key ?? "Uncategorized", Value = g.Count() })
                .ToListAsync();

            // Charts: Assets by Status (All time)
            vm.AssetsByStatus = await _context.Assets
                .GroupBy(a => a.Status)
                .Select(g => new ChartData { Label = g.Key, Value = g.Count() })
                .ToListAsync();

            // Charts: Purchases Over Time (Filtered by Date Range)
            var purchases = await _context.Assets
                .Where(a => a.PurchaseDate >= vm.StartDate && a.PurchaseDate <= vm.EndDate)
                .OrderBy(a => a.PurchaseDate)
                .ToListAsync();

            if (filterType == "Monthly")
            {
                // Group by Day
                 vm.AssetPurchasesOverTime = purchases
                    .GroupBy(a => a.PurchaseDate.HasValue ? a.PurchaseDate.Value.ToString("dd MMM") : "N/A")
                    .Select(g => new ChartData { Label = g.Key, Value = g.Count() })
                    .ToList();
            }
            else
            {
                 // Group by Month
                 vm.AssetPurchasesOverTime = purchases
                    .GroupBy(a => a.PurchaseDate.HasValue ? a.PurchaseDate.Value.ToString("MMM yyyy") : "N/A")
                    .Select(g => new ChartData { Label = g.Key, Value = g.Count() })
                    .ToList();
            }

            // Tabular Data: Recent Distributed Assets (Filtered)
            var recentDistributions = await _context.DistributedAssets
                .Include(d => d.Asset)
                .Include(d => d.Employee)
                .Where(d => d.AssignedDate >= vm.StartDate && d.AssignedDate <= vm.EndDate)
                .OrderByDescending(d => d.AssignedDate)
                .Take(10)
                .ToListAsync();

            vm.RecentActivities = recentDistributions.Select(d => new ReportItem
            {
                Title = $"Asset {d.Asset?.Brand} assigned to {d.Employee?.FullName}",
                Type = "Distribution",
                Date = d.AssignedDate,
                Status = "Completed"
            }).ToList();

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> GetRealTimeData(string filterType = "Monthly", DateTime? startDate = null, DateTime? endDate = null)
        {
            var now = DateTime.Now;
            DateTime start, end;

            if (startDate.HasValue && endDate.HasValue)
            {
                start = startDate.Value;
                end = endDate.Value;
            }
            else if (filterType == "Yearly")
            {
                start = new DateTime(now.Year, 1, 1);
                end = new DateTime(now.Year, 12, 31);
            }
            else
            {
                start = new DateTime(now.Year, now.Month, 1);
                end = start.AddMonths(1).AddDays(-1);
            }

            var totalAssets = await _context.Assets.CountAsync(a => a.IsActive);
            var totalEmployees = await _context.Employees.CountAsync(e => e.IsActive);
            var assignedAssets = await _context.Assets.CountAsync(a => a.IsActive && a.Status == "Assigned");
            var totalAssetValue = await _context.Assets.Where(a => a.IsActive).SumAsync(a => a.PurchasePrice ?? 0);

            // Charts: Assets by Category
            var assetsByCategory = await _context.Assets
                .GroupBy(a => a.Category)
                .Select(g => new ChartData { Label = g.Key ?? "Uncategorized", Value = g.Count() })
                .ToListAsync();

            // Charts: Assets by Status
            var assetsByStatus = await _context.Assets
                .GroupBy(a => a.Status)
                .Select(g => new ChartData { Label = g.Key, Value = g.Count() })
                .ToListAsync();

            // Charts: Purchases
            var purchases = await _context.Assets
                .Where(a => a.PurchaseDate >= start && a.PurchaseDate <= end)
                .OrderBy(a => a.PurchaseDate)
                .ToListAsync();

            List<ChartData> assetPurchasesOverTime;
            if (filterType == "Monthly")
            {
                 assetPurchasesOverTime = purchases
                    .GroupBy(a => a.PurchaseDate.HasValue ? a.PurchaseDate.Value.ToString("dd MMM") : "N/A")
                    .Select(g => new ChartData { Label = g.Key, Value = g.Count() })
                    .ToList();
            }
            else
            {
                 assetPurchasesOverTime = purchases
                    .GroupBy(a => a.PurchaseDate.HasValue ? a.PurchaseDate.Value.ToString("MMM yyyy") : "N/A")
                    .Select(g => new ChartData { Label = g.Key, Value = g.Count() })
                    .ToList();
            }

            return Json(new
            {
                totalAssets,
                totalEmployees,
                assignedAssets,
                totalAssetValue = totalAssetValue.ToString("C0"),
                assetsByCategory,
                assetsByStatus,
                assetPurchasesOverTime
            });
        }
    }
}
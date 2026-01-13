using AssetManagement.Data;
using AssetManagement.DataModel;
using System;
using System.Threading.Tasks;

namespace AssetManagement.Services
{
    public class AssetHistoryService
    {
        private readonly ApplicationDbContext _context;

        public AssetHistoryService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task LogHistoryAsync(Guid assetId, string action, string details, string? performedByUserName = null)
        {
            var history = new AssetHistory
            {
                AssetId = assetId,
                Action = action,
                Details = details,
                Date = DateTime.Now,
                PerformedByUserName = performedByUserName ?? "System"
            };

            _context.AssetHistories.Add(history);
            await _context.SaveChangesAsync();
        }
    }
}
using System;
using System.ComponentModel.DataAnnotations;

namespace AssetManagement.DataModel
{
    public class AssetHistory
    {
        [Key]
        public Guid HistoryId { get; set; } = Guid.NewGuid();

        public Guid AssetId { get; set; }
        public Asset? Asset { get; set; }

        public string Action { get; set; } = string.Empty; // Created, Updated, Assigned, Returned, Maintenance
        public string Details { get; set; } = string.Empty; // "Assigned to John Doe", "Status changed to Retired"
        
        public Guid? PerformedByUserId { get; set; } // Ideally linked to Identity User
        public string? PerformedByUserName { get; set; } // Store name for easier display

        public DateTime Date { get; set; } = DateTime.Now;
    }
}
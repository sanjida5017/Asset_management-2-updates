using System;
using System.Collections.Generic;

namespace AssetManagement.Models
{
    public class ReportsViewModel
    {
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public string FilterType { get; set; } = "Monthly"; // Monthly, Yearly, Custom

        // Key Metrics
        public int TotalAssets { get; set; }
        public int TotalEmployees { get; set; }
        public int AssignedAssets { get; set; }
        public decimal TotalAssetValue { get; set; }

        // Charts Data
        public List<ChartData> AssetsByCategory { get; set; } = new List<ChartData>();
        public List<ChartData> AssetsByStatus { get; set; } = new List<ChartData>();
        public List<ChartData> AssetPurchasesOverTime { get; set; } = new List<ChartData>();
        
        // Tabular Data
        public List<ReportItem> RecentActivities { get; set; } = new List<ReportItem>();
    }

    public class ChartData
    {
        public string Label { get; set; } = string.Empty;
        public decimal Value { get; set; }
    }

    public class ReportItem
    {
        public string Title { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty; // Asset, Employee, Distribution
        public DateTime Date { get; set; }
        public string Status { get; set; } = string.Empty;
    }
}
namespace Coshkat.Web.Models.Dashboard;

public class DashboardViewModel
{
    public string Scope { get; set; } = string.Empty;
    public decimal TodayTotal { get; set; }
    public int TodayCount { get; set; }
    public decimal MonthTotal { get; set; }
    public int MonthCount { get; set; }
    public decimal YearTotal { get; set; }
    public int ActiveProjects { get; set; }
    public int PendingClosings { get; set; }
    public List<TopItem> TopProjects { get; set; } = [];
    public List<TopItem> TopLocations { get; set; } = [];
    public List<TopItem> TopEmployees { get; set; } = [];
}

public class TopItem
{
    public string Name { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public int Count { get; set; }
}

namespace RestoManager.ViewModels;

public class HomeViewModel
{
    public int ActiveOrders { get; set; }
    public int ToPrepare { get; set; }
    public int FreeTables { get; set; }
    public int OccupiedTables { get; set; }
    public int ReservationsToday { get; set; }
    public bool ShowRevenue { get; set; }
    public decimal RevenueToday { get; set; }
}

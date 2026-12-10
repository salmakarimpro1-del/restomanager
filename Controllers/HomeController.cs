using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RestoManager.Data;
using RestoManager.Models;
using RestoManager.ViewModels;
using Restomanager.Models;

namespace Restomanager.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;
    public HomeController(ApplicationDbContext db) => _db = db;

    [Authorize]
    public async Task<IActionResult> Index()
    {
        var todayStart = DateTime.SpecifyKind(DateTime.Today, DateTimeKind.Local).ToUniversalTime();
        var todayEnd = todayStart.AddDays(1);

        var vm = new HomeViewModel
        {
            ActiveOrders = await _db.Orders.CountAsync(o => o.Status < OrderStatus.Completed),
            ToPrepare = await _db.Orders.CountAsync(o =>
                o.Status == OrderStatus.Confirmed || o.Status == OrderStatus.InPreparation),
            FreeTables = await _db.DiningTables.CountAsync(t => t.IsActive && t.Status == TableStatus.Available),
            OccupiedTables = await _db.DiningTables.CountAsync(t => t.IsActive && t.Status == TableStatus.Occupied),
            ReservationsToday = await _db.Reservations.CountAsync(r =>
                r.Status == ReservationStatus.Confirmed && r.StartUtc >= todayStart && r.StartUtc < todayEnd)
        };

        if (User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Gestionnaire))
        {
            vm.ShowRevenue = true;
            vm.RevenueToday = await _db.Payments
                .Where(p => p.PaidUtc >= todayStart && p.PaidUtc < todayEnd)
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;
        }

        return View(vm);
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}

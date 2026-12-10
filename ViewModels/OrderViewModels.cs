using Microsoft.AspNetCore.Mvc.Rendering;
using RestoManager.Models;

namespace RestoManager.ViewModels;

public static class OrderStatusInfo
{
    public static string Label(OrderStatus s) => s switch
    {
        OrderStatus.Pending => "En attente",
        OrderStatus.Confirmed => "Confirmée",
        OrderStatus.InPreparation => "En préparation",
        OrderStatus.Ready => "Prête",
        OrderStatus.Served => "Servie",
        OrderStatus.Completed => "Terminée",
        _ => "Annulée"
    };

    public static string Css(OrderStatus s) => s switch
    {
        OrderStatus.Pending => "bg-secondary",
        OrderStatus.Confirmed => "bg-primary",
        OrderStatus.InPreparation => "bg-warning text-dark",
        OrderStatus.Ready => "bg-info text-dark",
        OrderStatus.Served => "bg-success",
        OrderStatus.Completed => "bg-dark",
        _ => "bg-danger"
    };

    // Texte du bouton qui fait passer la commande à cet état.
    public static string Action(OrderStatus s) => s switch
    {
        OrderStatus.Confirmed => "Confirmer la commande",
        OrderStatus.InPreparation => "Lancer la préparation",
        OrderStatus.Ready => "Marquer prête",
        OrderStatus.Served => "Marquer servie",
        OrderStatus.Completed => "Terminer",
        _ => "Annuler"
    };
}

public class OrderListViewModel
{
    public List<CustomerOrder> Items { get; set; } = new();
    public string? Status { get; set; }
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
}

public class OrderCreateViewModel
{
    public List<SelectListItem> Tables { get; set; } = new();
}

public class OrderDetailsViewModel
{
    public CustomerOrder Order { get; set; } = null!;
    public List<OrderStatus> NextStatuses { get; set; } = new();
    public bool CanEditItems { get; set; }
    public bool CanPay { get; set; }
    public List<SelectListItem> Menu { get; set; } = new();
}
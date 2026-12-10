using Microsoft.AspNetCore.Mvc.Rendering;
using RestoManager.Models;

namespace RestoManager.ViewModels;

public class MenuItemListViewModel
{
    public List<MenuItem> Items { get; set; } = new();
    public string? Q { get; set; }
    public int? CategoryId { get; set; }
    public string? Availability { get; set; }
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public List<SelectListItem> Categories { get; set; } = new();
}
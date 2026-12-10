using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
using RestoManager.Models;

namespace RestoManager.ViewModels;

public class ReservationForm
{
    public int Id { get; set; }

    [Display(Name = "Client")]
    [Range(1, int.MaxValue, ErrorMessage = "Choisissez un client.")]
    public int CustomerId { get; set; }

    [Display(Name = "Table")]
    [Range(1, int.MaxValue, ErrorMessage = "Choisissez une table.")]
    public int TableId { get; set; }

    [Display(Name = "Date et heure")]
    [Required(ErrorMessage = "La date et l'heure sont obligatoires.")]
    [DataType(DataType.DateTime)]
    public DateTime? Start { get; set; }

    [Display(Name = "Nombre de convives")]
    [Range(1, 100, ErrorMessage = "Le nombre de convives doit être entre 1 et 100.")]
    public int PartySize { get; set; } = 2;

    [ValidateNever] public List<SelectListItem> Customers { get; set; } = new();
    [ValidateNever] public List<SelectListItem> Tables { get; set; } = new();
}

public class ReservationListViewModel
{
    public List<Reservation> Items { get; set; } = new();
    public DateTime? Date { get; set; }
    public bool History { get; set; }
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
}

public class FreeTablesViewModel
{
    public DateTime? Start { get; set; }
    public int PartySize { get; set; } = 2;
    public bool Searched { get; set; }
    public int DurationMinutes { get; set; }
    public List<DiningTable> Tables { get; set; } = new();
}
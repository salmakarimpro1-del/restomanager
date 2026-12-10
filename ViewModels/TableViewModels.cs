using System.ComponentModel.DataAnnotations;
using RestoManager.Models;

namespace RestoManager.ViewModels;

public class TableForm
{
    public int Id { get; set; }

    [Display(Name = "Numéro")]
    [Range(1, 9999, ErrorMessage = "Le numéro doit être entre 1 et 9999.")]
    public int Number { get; set; }

    [Display(Name = "Capacité (nombre de places)")]
    [Range(1, 100, ErrorMessage = "La capacité doit être entre 1 et 100.")]
    public int Capacity { get; set; }

    [Display(Name = "Emplacement")]
    [StringLength(100, ErrorMessage = "100 caractères maximum.")]
    public string? Location { get; set; }
}

public class TableListItem
{
    public DiningTable Table { get; set; } = null!;
    public TableStatus DisplayStatus { get; set; }
}
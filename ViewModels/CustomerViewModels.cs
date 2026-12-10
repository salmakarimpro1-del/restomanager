using System.ComponentModel.DataAnnotations;
using RestoManager.Models;

namespace RestoManager.ViewModels;

public class CustomerForm
{
    public int Id { get; set; }

    [Display(Name = "Nom complet")]
    [Required(ErrorMessage = "Le nom est obligatoire.")]
    [StringLength(150, ErrorMessage = "150 caractères maximum.")]
    public string FullName { get; set; } = string.Empty;

    [Display(Name = "Téléphone")]
    [Required(ErrorMessage = "Le téléphone est obligatoire.")]
    [RegularExpression(@"^[0-9+\s().\-]{6,30}$", ErrorMessage = "Numéro de téléphone invalide.")]
    public string Phone { get; set; } = string.Empty;

    [Display(Name = "E-mail")]
    [EmailAddress(ErrorMessage = "Adresse e-mail invalide.")]
    [StringLength(150, ErrorMessage = "150 caractères maximum.")]
    public string? Email { get; set; }
}

public class CustomerListViewModel
{
    public List<Customer> Items { get; set; } = new();
    public string? Q { get; set; }
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
}

public class CustomerDetailsViewModel
{
    public Customer Customer { get; set; } = null!;
    public List<Reservation> Reservations { get; set; } = new();
}
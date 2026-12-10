using System.ComponentModel.DataAnnotations;

namespace RestoManager.ViewModels;

public class CategoryForm
{
    public int Id { get; set; }

    [Display(Name = "Nom")]
    [Required(ErrorMessage = "Le nom est obligatoire.")]
    [StringLength(100, ErrorMessage = "100 caractères maximum.")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Description")]
    [StringLength(500, ErrorMessage = "500 caractères maximum.")]
    public string? Description { get; set; }
}
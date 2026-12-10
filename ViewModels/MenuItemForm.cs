using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace RestoManager.ViewModels;

public class MenuItemForm
{
    public int Id { get; set; }

    [Display(Name = "Nom")]
    [Required(ErrorMessage = "Le nom est obligatoire.")]
    [StringLength(150, ErrorMessage = "150 caractères maximum.")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Description")]
    [StringLength(1000, ErrorMessage = "1000 caractères maximum.")]
    public string? Description { get; set; }

    [Display(Name = "Prix (MAD)")]
    [Range(0.01, 100000, ErrorMessage = "Le prix doit être supérieur à 0.")]
    public decimal Price { get; set; }

    [Display(Name = "Catégorie")]
    [Range(1, int.MaxValue, ErrorMessage = "Choisissez une catégorie.")]
    public int CategoryId { get; set; }

    [Display(Name = "Disponible")]
    public bool IsAvailable { get; set; } = true;

    [Display(Name = "Temps de préparation (minutes)")]
    [Range(0, 600, ErrorMessage = "Entre 0 et 600 minutes.")]
    public int PrepMinutes { get; set; }

    [Display(Name = "Image")]
    public IFormFile? ImageFile { get; set; }

    public string? ExistingImagePath { get; set; }

    [ValidateNever]
    public List<SelectListItem> Categories { get; set; } = new();
}
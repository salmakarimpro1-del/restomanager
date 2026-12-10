using Microsoft.AspNetCore.Identity;

namespace RestoManager.Models;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;

    // RG-15 : un compte désactivé ne peut plus se connecter mais reste dans l'historique.
    public bool IsActive { get; set; } = true;
}

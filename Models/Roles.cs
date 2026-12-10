namespace RestoManager.Models;

public static class Roles
{
    public const string Admin = "Administrateur";
    public const string Gestionnaire = "Gestionnaire";
    public const string Serveur = "Serveur";
    public const string Cuisinier = "Cuisinier";

    // Combinaisons utilisées dans [Authorize(Roles = ...)]
    public const string Managers = Admin + "," + Gestionnaire;
    public const string Front = Admin + "," + Gestionnaire + "," + Serveur;

    public static readonly string[] All = { Admin, Gestionnaire, Serveur, Cuisinier };
}
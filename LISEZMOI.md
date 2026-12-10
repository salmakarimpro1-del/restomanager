# RestoManager – Fondations (phases 5 à 7 + cœur de la phase 10)

Contenu : entités, DbContext (contraintes du cahier des charges), seeder des rôles,
et le service des commandes (parcours d'état, stock, paiement).
Non compilé ni testé dans l'environnement de Claude : à compiler chez vous (étape 3).

## 1. Créer la solution
```
dotnet new mvc --auth Individual -n RestoManager --framework net8.0
cd RestoManager
dotnet add package Microsoft.EntityFrameworkCore.SqlServer --version 8.0.*
dotnet add package Microsoft.EntityFrameworkCore.Tools --version 8.0.*
dotnet add package Microsoft.AspNetCore.Identity.EntityFrameworkCore --version 8.0.*
dotnet add package Microsoft.AspNetCore.Identity.UI --version 8.0.*
```

## 2. Copier les fichiers
Copiez les dossiers Models, Data et Services dans le projet.
Supprimez le ApplicationDbContext.cs généré par le modèle (dans Data/) : le nôtre le remplace.

## 3. Program.cs (remplacer la configuration Identity/DbContext générée)
```csharp
var conn = builder.Configuration.GetConnectionString("DefaultConnection")
           ?? throw new InvalidOperationException("Connexion introuvable.");
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(conn));

builder.Services.AddDefaultIdentity<ApplicationUser>(o =>
{
    o.SignIn.RequireConfirmedAccount = false;
    o.Password.RequiredLength = 8;
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.AddScoped<IOrderService, OrderService>();

// ... après var app = builder.Build();
using (var scope = app.Services.CreateScope())
    await DbSeeder.SeedAsync(scope.ServiceProvider, app.Configuration);
```
Ajoutez les `using RestoManager.Data; using RestoManager.Models; using RestoManager.Services;`.
Dans appsettings.json : base `RestoManagerDB` sur `(localdb)\\MSSQLLocalDB`.

## 4. Compte administrateur (hors GitHub)
```
dotnet user-secrets init
dotnet user-secrets set "Seed:AdminEmail" "admin@restomanager.local"
dotnet user-secrets set "Seed:AdminPassword" "UnMotDePasse!Solide1"
```

## 5. Base de données
```
dotnet ef migrations add InitialCreate
dotnet ef database update
```

## Correspondance avec le cahier des charges
- RG-04 : index unique filtré sur Orders (statut < Terminée)
- RG-01, RG-13 et prix > 0 : contraintes CHECK
- RG-02, 03, 05, 08, 09, 12 et BF-18, 26, 29, 30, 31, 33 : OrderService
- Section 10.1 : OrderWorkflow
- BNF-03 : transactions dans ChangeStatusAsync et AddPaymentAsync

## Reste à faire
ReservationService (RG-06, RG-07), contrôleurs et vues, tableau de bord, rapports, tests unitaires.

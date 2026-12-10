using RestoManager.Models;

namespace RestoManager.Services;

// Section 10.1 du cahier des charges : parcours autorisé d'une commande et profils habilités.
public static class OrderWorkflow
{
    private const string A = Roles.Admin;
    private const string G = Roles.Gestionnaire;
    private const string S = Roles.Serveur;
    private const string C = Roles.Cuisinier;

    private static readonly Dictionary<(OrderStatus From, OrderStatus To), string[]> Rules = new()
    {
        [(OrderStatus.Pending,       OrderStatus.Confirmed)]     = new[] { S, G, A },
        [(OrderStatus.Pending,       OrderStatus.Cancelled)]     = new[] { S, G, A },
        [(OrderStatus.Confirmed,     OrderStatus.InPreparation)] = new[] { C, G, A },
        [(OrderStatus.Confirmed,     OrderStatus.Cancelled)]     = new[] { G, A },
        [(OrderStatus.InPreparation, OrderStatus.Ready)]         = new[] { C, G, A },
        [(OrderStatus.InPreparation, OrderStatus.Cancelled)]     = new[] { G, A },
        [(OrderStatus.Ready,         OrderStatus.Served)]        = new[] { S, G, A },
        [(OrderStatus.Served,        OrderStatus.Completed)]     = new[] { S, G, A },
    };

    // BF-29 : tout changement hors parcours est rejeté.
    public static bool IsAllowedPath(OrderStatus from, OrderStatus to) => Rules.ContainsKey((from, to));

    public static bool RoleCanDo(OrderStatus from, OrderStatus to, IEnumerable<string> roles) =>
        Rules.TryGetValue((from, to), out var allowed) && roles.Any(r => allowed.Contains(r));

    // États vers lesquels ce profil peut faire avancer la commande.
    public static List<OrderStatus> NextStatuses(OrderStatus from, IEnumerable<string> roles)
    {
        var roleList = roles.ToList();
        return Rules
            .Where(r => r.Key.From == from && roleList.Any(x => r.Value.Contains(x)))
            .Select(r => r.Key.To)
            .ToList();
    }
}

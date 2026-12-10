namespace RestoManager.Models;

public enum OrderStatus
{
    Pending = 0,        // En attente
    Confirmed = 1,      // Confirmée
    InPreparation = 2,  // En préparation
    Ready = 3,          // Prête
    Served = 4,         // Servie
    Completed = 5,      // Terminée (état final)
    Cancelled = 6       // Annulée (état final)
}

public enum TableStatus
{
    Available = 0,
    Occupied = 1,
    Reserved = 2,       // à calculer à partir des réservations (voir ReservationService, étape suivante)
    OutOfService = 3
}

public enum ReservationStatus { Confirmed = 0, Cancelled = 1, Completed = 2 }

public enum PaymentMethod { Cash = 0, Card = 1 }

public enum StockMovementType { In = 0, Out = 1, Adjustment = 2 }

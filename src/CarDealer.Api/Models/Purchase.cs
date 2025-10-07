using System.ComponentModel.DataAnnotations.Schema;


namespace CarDealer.Api.Models;


public class Purchase
{
public int Id { get; set; }


// FK to Vehicle
public int VehicleId { get; set; }
public Vehicle? Vehicle { get; set; }


// FK to Identity User (string key)
public string CustomerId { get; set; } = string.Empty;


[Column(TypeName = "decimal(18,2)")]
public decimal PriceAtPurchase { get; set; }


public PurchaseStatus Status { get; set; } = PurchaseStatus.Requested;


public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
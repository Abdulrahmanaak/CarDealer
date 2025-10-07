using CarDealer.Api.Models;


namespace CarDealer.Api.Models;


public record PurchaseCreateRequest(int VehicleId);


public record PurchaseResponse(
int Id,
int VehicleId,
string VehicleMake,
string VehicleModel,
int VehicleYear,
decimal PriceAtPurchase,
PurchaseStatus Status,
DateTime CreatedAt
);
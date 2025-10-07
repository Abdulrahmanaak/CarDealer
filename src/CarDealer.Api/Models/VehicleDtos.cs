using System.ComponentModel.DataAnnotations;


namespace CarDealer.Api.Models;


public record VehicleResponse(
int Id,
string Make,
string Model,
int Year,
decimal Price,
VehicleStatus Status
);


public class VehicleCreateUpdateRequest
{
[Required, MaxLength(100)] public string Make { get; set; } = string.Empty;
[Required, MaxLength(100)] public string Model { get; set; } = string.Empty;
[Range(1900, 2100)] public int Year { get; set; }
[Range(0, 10000000)] public decimal Price { get; set; }
public VehicleStatus Status { get; set; } = VehicleStatus.Available; // Admin may set on create/update
}
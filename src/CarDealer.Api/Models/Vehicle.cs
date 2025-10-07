using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace CarDealer.Api.Models;


public class Vehicle
{
public int Id { get; set; }


[Required, MaxLength(100)]
public string Make { get; set; } = string.Empty;


[Required, MaxLength(100)]
public string Model { get; set; } = string.Empty;


[Range(1900, 2100)]
public int Year { get; set; }


[Column(TypeName = "decimal(18,2)")]
[Range(0, 10000000)]
public decimal Price { get; set; }


public VehicleStatus Status { get; set; } = VehicleStatus.Available;
}
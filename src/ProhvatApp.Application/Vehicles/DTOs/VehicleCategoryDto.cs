namespace ProhvatApp.Application.Vehicles.DTOs;

public class VehicleCategoryDto
{
    public System.Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Season { get; set; }
    public int Metric { get; set; }
}

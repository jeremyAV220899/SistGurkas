using System.ComponentModel.DataAnnotations;

namespace SistGurkas.Models.Estructura;

public sealed class UnidadVm
{
    public int IdUnidad { get; set; }
    public string CodigoUnidad { get; set; } = "";
    public string? RazonSocial { get; set; }
    public string? RucUnidad { get; set; }
    public string? NombreComercial { get; set; }
    public string? Direccion { get; set; }
    public string? Contacto { get; set; }
    public string? Telefono { get; set; }
    public string? Celular { get; set; }
    public string? Correo { get; set; }
    public int CantidadSedes { get; set; }
    public int CantidadUbicaciones { get; set; }
}

public sealed class SedeVm
{
    public int IdSede { get; set; }
    public string CodigoSede { get; set; } = "";
    public string? NombreSede { get; set; }
    public string CodigoUnidad { get; set; } = "";
    public string? UnidadRazonSocial { get; set; }
    public string? Direccion { get; set; }
    public string? Contacto { get; set; }
    public string? Correo { get; set; }
    public string? Celular { get; set; }
    public int CantidadUbicaciones { get; set; }
}

public sealed class UnidadOpcionVm
{
    public string CodigoUnidad { get; set; } = "";
    public string RazonSocial { get; set; } = "";
}

public sealed class UbicacionGeoVm
{
    public long IdGeo { get; set; }
    public string TipoEntidad { get; set; } = "";
    public int IdEntidad { get; set; }
    public string CodigoEntidad { get; set; } = "";
    public string Alias { get; set; } = "";
    public double Latitud { get; set; }
    public double Longitud { get; set; }
    public int RadioMetros { get; set; }
    public bool Activo { get; set; }
}

public class UnidadCrearVm
{
    [Required, StringLength(250)] public string RazonSocial { get; set; } = "";
    [StringLength(20)] public string? RucUnidad { get; set; }
    [StringLength(100)] public string? NombreComercial { get; set; }
    [StringLength(250)] public string? Direccion { get; set; }
    [StringLength(250)] public string? Contacto { get; set; }
    [StringLength(20)] public string? Telefono { get; set; }
    [StringLength(20)] public string? Celular { get; set; }
    [EmailAddress, StringLength(100)] public string? Correo { get; set; }
}

public class SedeCrearVm
{
    [Required, StringLength(250)] public string NombreSede { get; set; } = "";
    [Required, StringLength(20)] public string CodigoUnidad { get; set; } = "";
    [StringLength(250)] public string? Direccion { get; set; }
    [StringLength(250)] public string? Contacto { get; set; }
    [EmailAddress, StringLength(100)] public string? Correo { get; set; }
    [StringLength(20)] public string? Celular { get; set; }
}

public sealed class UbicacionGeoCrearVm
{
    [Required] public string TipoEntidad { get; set; } = "";
    [Range(1, int.MaxValue)] public int IdEntidad { get; set; }
    [Required, StringLength(500)] public string Alias { get; set; } = "";
    [Range(-90, 90)] public double Latitud { get; set; }
    [Range(-180, 180)] public double Longitud { get; set; }
    [Range(1, 100000)] public int RadioMetros { get; set; } = 100;
}

public sealed class UnidadEditarVm : UnidadCrearVm { public int IdUnidad { get; set; } }
public sealed class SedeEditarVm : SedeCrearVm { public int IdSede { get; set; } }
public sealed class UbicacionGeoEstadoVm { public long IdGeo { get; set; } [Required] public bool Activo { get; set; } }

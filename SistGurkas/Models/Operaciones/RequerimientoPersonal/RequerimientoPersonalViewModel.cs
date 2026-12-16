using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace SistGurkas.Models.Operaciones.RequerimientoPersonal;

public class RequerimientoPersonalViewModel
{
    public string Usuario { get; set; } = "";
    public string MapsKey { get; set; } = "";
    public DateTime Hoy { get; set; }
    public List<EmpresaCatalogo> Empresas { get; set; } = new();
    public List<UnidadCatalogo> Unidades { get; set; } = new();
    public List<SedeCatalogo> Sedes { get; set; } = new();
    public string? ErrorCatalogos { get; set; }
    public List<PuestoCatalogo> Puestos { get; set; } = new();
}
public record EmpresaCatalogo(int Id, string Nombre);
public record UnidadCatalogo(string Id, int EmpresaId, string NombreComercial, string RazonSocial);
public record SedeCatalogo(string Id, int EmpresaId, string Empresa, string UnidadId, string Unidad, string Sede, string Direccion, double? Lat, double? Lng);
public record PuestoCatalogo(int Id, string Area, string Nombre);
public class RequerimientoRequest
{
    public long Id { get; set; }
    public int Version { get; set; }
    [Range(1,int.MaxValue)] public int EmpresaId { get; set; }
    [Required] public string UnidadId { get; set; } = "";
    [Required] public string SedeId { get; set; } = "";
    public DateTime FechaRequerida { get; set; }
    [Required, StringLength(100)] public string Motivo { get; set; } = "";
    [Required, StringLength(20)] public string Prioridad { get; set; } = "Normal";
    [StringLength(2000)] public string? Observaciones { get; set; }
    [StringLength(1000)] public string? MotivoCambio { get; set; }
    public bool Enviar { get; set; }
    public List<RequerimientoDetalle> Detalles { get; set; } = new();
}
public class RequerimientoDetalle
{
    [Range(1,int.MaxValue)] public int PuestoId { get; set; }
    [Range(1,10000)] public int Cantidad { get; set; }
    [Range(0,600)] public int ExperienciaMeses { get; set; }
    [Required] public string Sucamec { get; set; } = "No requerido";
    [Required] public string Licencia { get; set; } = "No requerida";
    [Required] public string Instruccion { get; set; } = "No especificado";
    [Required] public string Turno { get; set; } = "Rotativo";
    [Range(1,24)] public int Horas { get; set; } = 12;
    [Required, StringLength(30)] public string Regimen { get; set; } = "6x1";
    [StringLength(2000)] public string? Requisitos { get; set; }
}
public class RequerimientoRegistro
{
    public long Id { get; set; }
    public int Version { get; set; }
    public string Codigo => $"REQ-{Id:D8}";
    public string Usuario { get; set; } = "";
    public DateTime FechaSolicitud { get; set; }
    public string Estado { get; set; } = "Borrador";
    public RequerimientoRequest Datos { get; set; } = new();
    public SedeCatalogo? SedeRegistrada { get; set; }
    public List<PuestoCatalogo> PuestosRegistrados { get; set; } = new();
    public List<RequerimientoMovimiento> Bitacora { get; set; } = new();
}
public record RequerimientoMovimiento(DateTime Fecha, string Usuario, string Accion, string Motivo, string? Antes, string? Despues);
public class RequerimientoAccion
{
    public long Id { get; set; }
    public int Version { get; set; }
    [Required, StringLength(1000)] public string Motivo { get; set; } = "";
}

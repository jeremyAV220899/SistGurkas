#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
namespace SistGurkas.Models.RRHH.Reclutamiento
{
 public sealed class MetaUsuarioItem { public int IdUsuario {get;set;} public string Usuario {get;set;}=""; public bool Estado {get;set;} }
 public sealed class MetaFila {
  public int IdUsuario {get;set;} public int IdExcepcion {get;set;} public string Usuario {get;set;}="";
  public int? Llamadas {get;set;} public int? Citados {get;set;} public int? Mensual {get;set;}
  public bool ActivoDia {get;set;} public bool ActivoMes {get;set;} public bool UsuarioActivo {get;set;}
  public DateTime Inicio {get;set;} public DateTime Fin {get;set;} public DateTime? Cancelacion {get;set;}
  public string Tipo {get;set;}=""; public string Version {get;set;}=""; public string Motivo {get;set;}="";
  public string VigenteDia {get;set;}=""; public string VigenteMes {get;set;}="";
 }
 public sealed class MetaMovimiento { public string Usuario {get;set;}=""; public string Accion {get;set;}=""; public DateTime Fecha {get;set;} public string Responsable {get;set;}=""; public string Motivo {get;set;}=""; public string Anterior {get;set;}=""; public string Nuevo {get;set;}=""; }
 public sealed class MetasViewModel {
  public List<MetaUsuarioItem> Usuarios {get;set;}=new List<MetaUsuarioItem>(); public List<MetaFila> Filas {get;set;}=new List<MetaFila>(); public List<MetaMovimiento> Movimientos {get;set;}=new List<MetaMovimiento>();
  public int? IdUsuario {get;set;} public string Seccion {get;set;}="H"; public DateTime Hoy {get;set;} public int Pagina {get;set;}=1; public int Tamano {get;set;}=10; public int Total {get;set;}
 }
 public sealed class MetaGuardarInput {
  [Range(1,int.MaxValue)] public int IdUsuario {get;set;}
  [Required,RegularExpression("^[HDM]$")] public string Tipo {get;set;}="H";
  [Range(0,int.MaxValue)] public int? Llamadas {get;set;} [Range(0,int.MaxValue)] public int? Citados {get;set;} [Range(0,int.MaxValue)] public int? Mensual {get;set;}
  public bool Activo {get;set;}=true; public string? Inicio {get;set;} public string? Fin {get;set;}
  [Required,StringLength(500)] public string Motivo {get;set;}=""; public string? Version {get;set;}
 }
}

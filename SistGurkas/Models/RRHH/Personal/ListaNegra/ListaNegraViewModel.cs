using System;
using System.Collections.Generic;
namespace SistGurkas.Models.RRHH.Personal.ListaNegra;
public class Incidencia {
 public int IdListaNegra {get;set;}
 public string ApellidosNombres {get;set;} = "";
 public string? TipoDocumento {get;set;}
 public string? NumeroDocumento {get;set;}
 public string? Celular {get;set;}
 public int? IdEmpresa {get;set;}
 public int IdPuesto {get;set;}
 public int IdArea {get;set;}
 public string? NombrePuesto {get;set;}
 public string? NombreArea {get;set;}
 public string? CodUnidad {get;set;}
 public string? CodSede {get;set;}
 public int? IdMotivoListaNegra {get;set;}
 public string? Observaciones {get;set;}
 public bool Activo {get;set;}
}
public class Opcion { public int Id {get;set;} public string Nombre {get;set;} = ""; }
public class PuestoOpcion : Opcion { public int IdArea {get;set;} public bool Activo {get;set;} }
public class AreaOpcion : Opcion { public bool Activo {get;set;} }
public class ListaNegraViewModel {
 public List<Incidencia> Registros {get;set;} = new();
 public List<Opcion> Motivos {get;set;} = new();
 public List<AreaOpcion> Areas {get;set;} = new();
 public List<PuestoOpcion> Puestos {get;set;} = new();
 public List<Opcion> Empresas {get;set;} = new();
}

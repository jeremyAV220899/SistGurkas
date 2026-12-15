using System.Collections.Generic;
namespace SistGurkas.Models.Configuracion.Reclutamiento;
public class AreaCatalogo {
 public int IdArea {get;set;}
 public string CodArea {get;set;} = "";
 public string NombreArea {get;set;} = "";
 public bool Activo {get;set;}
 public bool Disponible {get;set;}
 public int TotalPuestos {get;set;}
}
public class PuestoCatalogo {
 public int IdPuesto {get;set;}
 public int IdArea {get;set;}
 public string CodPuesto {get;set;} = "";
 public string NombrePuesto {get;set;} = "";
 public string NombreArea {get;set;} = "";
 public bool Activo {get;set;}
 public bool AreaActiva {get;set;}
 public bool AreaDisponible {get;set;}
 public bool DisponibleEfectivo => Activo && AreaActiva && AreaDisponible && Disponible;
 public bool Disponible {get;set;}
}
public class CatalogosConfiguracionViewModel {
 public List<AreaCatalogo> Areas {get;set;} = new();
 public List<PuestoCatalogo> Puestos {get;set;} = new();
 public string Buscar {get;set;} = "";
 public string Estado {get;set;} = "todos";
 public int IdArea {get;set;}
}

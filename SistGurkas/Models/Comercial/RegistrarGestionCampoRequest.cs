namespace SistGurkas.Models.Comercial;
public class RegistrarGestionCampoRequest {
 public string Autor {get;set;}=""; public string Empresa {get;set;}=""; public string? Ruc {get;set;} public string? Contacto {get;set;} public string Tipo {get;set;}="Visita de campo"; public DateTime FechaHora {get;set;}=DateTime.Now; public string Resultado {get;set;}=""; public bool ContactoEfectivo {get;set;} public string? ServicioOfrecido {get;set;} public string? Comentario {get;set;} public string? ProximaAccion {get;set;} public DateTime? FechaProximaAccion {get;set;} public bool CrearProspecto {get;set;}
 public int? PuestosEstimados {get;set;} public decimal? FacturacionMensualEstimada {get;set;} public decimal? ProbabilidadCierre {get;set;} public DateTime? FechaDecisionEstimada {get;set;}
}

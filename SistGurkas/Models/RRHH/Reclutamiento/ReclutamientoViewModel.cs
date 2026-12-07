using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;

namespace SistGurkas.Models.RRHH.Reclutamiento;

public static class CatalogosReclutamiento
{
    public static readonly string[] Procedencias = { "Facebook", "CompuTrabajo", "Referidos", "Cedrick", "Página", "Feria", "Sucamec", "Ex Trabajador", "Rebuscados", "Chat Bot", "WhatsApp", "JP", "TikTok", "Valery", "Propio", "Pandape", "Indeed", "Otros" };
    public static readonly string[] Resultados = { "Contestó", "No contesta", "Volver a llamar", "Número incorrecto", "Ocupado" };
    public static readonly string[] Disponibilidades = { "Inmediata", "En 3 días", "En 7 días", "En 15 días", "En 30 días", "Previa coordinación", "No disponible", "Por confirmar" };
    public static readonly string[] CursosSucamec = { "No tiene", "Vigente", "Vencido", "Sin información" };
    public static readonly string[] Intereses = { "Sí", "No", "Pendiente" };
}
public class RegistroLlamadaRequest : IValidatableObject
{
    [Required, RegularExpression("^(DNI|CE)$", ErrorMessage = "Selecciona un tipo de documento válido.")] public string TipoDocumento { get; set; } = "DNI";
    [StringLength(12)] public string? Dni { get; set; }
    [StringLength(100), RegularExpression(@"^[\p{L}\p{M} '’-]+$", ErrorMessage = "Los nombres no deben contener números.")] public string? Nombres { get; set; }
    [StringLength(100), RegularExpression(@"^[\p{L}\p{M} '’-]+$", ErrorMessage = "Los apellidos no deben contener números.")] public string? Apellidos { get; set; }
    [Required, RegularExpression(@"^9[0-9]{8}$", ErrorMessage = "Ingresa un celular peruano de 9 dígitos que comience con 9.")] public string Celular { get; set; } = "";
    [Range(18, 120)] public int? Edad { get; set; }
    [Range(1, int.MaxValue)] public int? IdDistrito { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public string? Distrito { get; set; }
    [Required] public string Procedencia { get; set; } = "";
    [StringLength(150)] public string? DetalleProcedencia { get; set; }
    [StringLength(100)] public string? Puesto { get; set; }
    [StringLength(1000)] public string? Experiencia { get; set; }
     public bool? ActualmenteTrabaja { get; set; }
    [Range(0, 1000000)] public decimal? PretensionSalarial { get; set; }
    [StringLength(100)] public string? Disponibilidad { get; set; }
    [StringLength(20)] public string? CursoSucamec { get; set; }
    [Required] public string Resultado { get; set; } = "";
    [Required] public string Interes { get; set; } = "Pendiente";
    public DateTime? ProximaLlamada { get; set; }
    [StringLength(2000)] public string? Observaciones { get; set; }
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Resultado == "Contestó")
        {
            foreach (var campo in new[] { (nameof(Nombres), Nombres), (nameof(Puesto), Puesto), (nameof(Experiencia), Experiencia), (nameof(Disponibilidad), Disponibilidad), (nameof(CursoSucamec), CursoSucamec) })
                if (string.IsNullOrWhiteSpace(campo.Item2)) yield return new ValidationResult("Completa este campo cuando el candidato contesta.", new[] { campo.Item1 });
            if (!ActualmenteTrabaja.HasValue) yield return new ValidationResult("Indica si actualmente trabaja.", new[] { nameof(ActualmenteTrabaja) });
        }
        if (string.IsNullOrEmpty(Dni)) yield break;
        var patron = TipoDocumento == "DNI" ? "^[0-9]{8}$" : "^[A-Za-z0-9]{1,12}$";
        if (!System.Text.RegularExpressions.Regex.IsMatch(Dni, patron))
            yield return new ValidationResult(TipoDocumento == "DNI" ? "El DNI debe tener 8 dígitos." : "Ingresa un carné de hasta 12 caracteres alfanuméricos.", new[] { nameof(Dni) });
    }
}
public class LlamadaRegistro : RegistroLlamadaRequest
{
    public long Id { get; set; }
    public string UsuarioId { get; set; } = "";
    public DateTime FechaHora { get; set; }
}
public class ReclutamientoViewModel
{
    public DateTime Desde { get; set; }
    public DateTime Hasta { get; set; }
    public string Periodo { get; set; } = "hoy";
    public string? Buscar { get; set; }
    public string? Procedencia { get; set; }
    public string? Resultado { get; set; }
    public string Usuario { get; set; } = "";
    public List<LlamadaRegistro> PeriodoRegistros { get; set; } = new();
    public List<LlamadaRegistro> Registros { get; set; } = new();
    public RegistroLlamadaRequest Formulario { get; set; } = new();
    public bool AbrirModal { get; set; }
    public Dictionary<string, List<LlamadaRegistro>> Bitacoras { get; set; } = new();
    public int Candidatos => PeriodoRegistros.Select(x => x.Celular).Distinct().Count();
    public int Total => PeriodoRegistros.Count;
    public int Contestaron => PeriodoRegistros.Count(x => x.Resultado == "Contestó");
    public int SinRespuesta => PeriodoRegistros.Count(x => x.Resultado == "No contesta");
    public int Pendientes => PeriodoRegistros.Count(x => x.Resultado == "Volver a llamar");
    public decimal Tasa => Total == 0 ? 0 : Math.Round(100m * Contestaron / Total, 1);
}

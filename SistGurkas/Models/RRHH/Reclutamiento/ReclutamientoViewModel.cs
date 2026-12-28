using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;

namespace SistGurkas.Models.RRHH.Reclutamiento;

public static class CatalogosReclutamiento
{
    public static readonly string[] Resultados = { "Contestó", "No contesta", "Volver a llamar", "Número incorrecto", "Ocupado" };
    public static readonly string[] Disponibilidades = { "Inmediata", "En 3 días", "En 7 días", "En 15 días", "En 30 días", "Previa coordinación", "No disponible", "Por confirmar" };
    public static readonly string[] CursosSucamec = { "No tiene", "Vigente", "Vencido", "Sin información" };
    public static readonly string[] ResultadosRegistro = { "Contestó", "No contesta", "Número incorrecto" };
    public static readonly string[] Intereses = { "Sí", "No" };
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
    public string Procedencia { get; set; } = "";
    [StringLength(150)] public string? DetalleProcedencia { get; set; }
    [Range(1, int.MaxValue)] public int? IdArea { get; set; }
    [Range(1, int.MaxValue)] public int? IdPuesto { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public string? Area { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public string? Puesto { get; set; }
    [StringLength(1000)] public string? Experiencia { get; set; }
    public string? ExperienciaOpcion { get; set; }
    [Range(0, 100)] public int? ExperienciaAnios { get; set; }
    [Range(0, 11)] public int? ExperienciaMeses { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public int? ExperienciaMesesMin { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public int? ExperienciaMesesMax { get; set; }

    // La duración se deriva en servidor; nunca se aceptan límites enviados por el navegador.
    public (int Min, int Max)? ObtenerDuracionExperiencia()
    {
        switch (ExperienciaOpcion)
        {
            case "0": return (0, 0);
            case "lt3": return (0, 2);
            case "3": return (3, 3);
            case "gt3": return (4, 5);
            case "6": return (6, 6);
            case "9": return (9, 9);
            case "12": return (12, 12);
            case "24": return (24, 24);
            case "36": return (36, 36);
            case "48": return (48, 48);
            case "60": return (60, 60);
            case "custom":
                if (!ExperienciaAnios.HasValue || !ExperienciaMeses.HasValue ||
                    ExperienciaAnios.Value < 0 || ExperienciaAnios.Value > 100 ||
                    ExperienciaMeses.Value < 0 || ExperienciaMeses.Value > 11) return null;
                var total = ExperienciaAnios.Value * 12 + ExperienciaMeses.Value;
                return total <= 1200 ? (total, total) : ((int Min, int Max)?)null;
            default: return null;
        }
    }
    public string? TiempoExperienciaTexto => FormatearTiempoExperiencia(ExperienciaMesesMin, ExperienciaMesesMax);

    protected static string? FormatearTiempoExperiencia(int? minimo, int? maximo)
    {
            if (!minimo.HasValue || !maximo.HasValue) return null;
            int min = minimo.Value, max = maximo.Value;
            if (min < 0 || max > 1200 || min > max) return null;
            if (min == 0 && max == 0) return "Sin experiencia (0 meses completos)";
            if (min == 0 && max == 2) return "Menor a 3 meses";
            if (min == 4 && max == 5) return "Mayor a 3 y menor a 6 meses";
            if (min != max) return $"{min}–{max} meses";
            if (min < 12) return $"{min} meses";
            int anios = min / 12, meses = min % 12;
            return $"{anios} {(anios == 1 ? "año" : "años")}" + (meses == 0 ? "" : $" y {meses} {(meses == 1 ? "mes" : "meses")}");
    }
     public bool? ActualmenteTrabaja { get; set; }
    [Range(0, 1000000)] public decimal? PretensionSalarial { get; set; }
    [StringLength(100)] public string? Disponibilidad { get; set; }
    [StringLength(20)] public string? CursoSucamec { get; set; }
    public bool? LicenciaL4 { get; set; }
    [Required] public string Resultado { get; set; } = "";
    public string? Interes { get; set; }
    public DateTime? ProximaLlamada { get; set; }
    public DateTime? FechaEntrevista { get; set; }
    public string? TipoEntrevista { get; set; }
    public int? IdEmpresaEntrevista { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public string? NombreEmpresaEntrevista { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public string? DireccionEntrevista { get; set; }
    [StringLength(2000)] public string? Observaciones { get; set; }
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Resultado == "Contestó" && Interes == "Sí")
        {
            if (string.IsNullOrWhiteSpace(Procedencia)) yield return new ValidationResult("Selecciona una procedencia.", new[] { nameof(Procedencia) });
            if (!IdArea.HasValue) yield return new ValidationResult("Selecciona un área.", new[] { nameof(IdArea) });
            if (!IdPuesto.HasValue) yield return new ValidationResult("Selecciona un puesto.", new[] { nameof(IdPuesto) });
            foreach (var campo in new[] { (nameof(Nombres), Nombres), (nameof(Dni), Dni), (nameof(Apellidos), Apellidos), (nameof(Experiencia), Experiencia), (nameof(Disponibilidad), Disponibilidad), (nameof(CursoSucamec), CursoSucamec) })
                if (string.IsNullOrWhiteSpace(campo.Item2)) yield return new ValidationResult("Completa este campo cuando el candidato contesta.", new[] { campo.Item1 });
            if (!ActualmenteTrabaja.HasValue) yield return new ValidationResult("Indica si actualmente trabaja.", new[] { nameof(ActualmenteTrabaja) });
            if (!LicenciaL4.HasValue) yield return new ValidationResult("Indica si tiene licencia L4.", new[] { nameof(LicenciaL4) });
        }
        if (Resultado == "Contestó" && Interes == "No")
        {
            if (string.IsNullOrWhiteSpace(Observaciones)) yield return new ValidationResult("Indica el motivo de desinterés.", new[] { nameof(Observaciones) });
            yield break;
        }
        if (string.IsNullOrEmpty(Dni)) yield break;
        var patron = TipoDocumento == "DNI" ? "^[0-9]{8}$" : "^[A-Za-z0-9]{1,12}$";
        if (!System.Text.RegularExpressions.Regex.IsMatch(Dni, patron))
            yield return new ValidationResult(TipoDocumento == "DNI" ? "El DNI debe tener 8 dígitos." : "Ingresa un carné de hasta 12 caracteres alfanuméricos.", new[] { nameof(Dni) });
    }
}
public class LlamadaRegistro : RegistroLlamadaRequest
{
    // V59: duración actual solo para mostrar; no sustituye la ficha histórica ni se guarda por POST.
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever, System.Text.Json.Serialization.JsonIgnore]
    public int? ExperienciaActualMesesMin { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever, System.Text.Json.Serialization.JsonIgnore]
    public int? ExperienciaActualMesesMax { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public string? TiempoExperienciaActualTexto => FormatearTiempoExperiencia(ExperienciaActualMesesMin, ExperienciaActualMesesMax);
    public bool SoloObservacionListaNegra { get; set; }
    public string? ResumenObservacionListaNegra { get; set; }
    public long Id { get; set; }
    public string UsuarioId { get; set; } = "";
    public DateTime FechaHora { get; set; }
    public DateTime? EntrevistaReprogramada { get; set; }
    public DateTime? EntrevistaVigente => EntrevistaReprogramada ?? FechaEntrevista;
    public bool PuedeReintentar => Resultado == "No contesta" || Resultado == "Volver a llamar" || Resultado == "Ocupado" || (Resultado == "Contestó" && Interes == "No" && !SoloObservacionListaNegra);
    public bool PuedeCitar => Resultado == "Contestó" && Interes == "Sí";
}
public class ReclutamientoViewModel
{
    // V48: null indica ausencia de objetivo vigente. Cero es un objetivo válido.
    public int? MetaLlamadas { get; set; }
    public int? MetaCitados { get; set; }
    public int? MetaCitadosMes { get; set; }
    public bool ErrorMetas { get; set; }
    public int CitadosMes { get; set; }
    public DateTime FechaMetas { get; set; }
    public int LlamadasHoy { get; set; }
    public int CitadosHoy { get; set; }
    public DateTime Desde { get; set; }
    public DateTime Hasta { get; set; }
    public string Periodo { get; set; } = "hoy";
    public string? Buscar { get; set; }
    public string? Procedencia { get; set; }
    public List<string> ProcedenciasFiltro { get; set; } = new();
    public List<string> ProcedenciasActivas { get; set; } = new();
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
    public int Pendientes => PeriodoRegistros.Count(x => x.ProximaLlamada.HasValue && (x.Resultado == "No contesta" || x.Resultado == "Volver a llamar" || x.Resultado == "Ocupado"));
    public decimal Tasa => Total == 0 ? 0 : Math.Round(100m * Contestaron / Total, 1);
}

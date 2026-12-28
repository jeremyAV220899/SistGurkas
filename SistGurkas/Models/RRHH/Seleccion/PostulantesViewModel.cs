using System;
using System.Collections.Generic;

namespace SistGurkas.Models.RRHH.Seleccion;

public sealed class PostulantesFiltro
{
    public string? Buscar { get; set; }
    public int? Reclutador { get; set; }
    public int? Puesto { get; set; }
    public int? Empresa { get; set; }
    public string? Modalidad { get; set; }
    public DateTime? Desde { get; set; }
    public DateTime? Hasta { get; set; }
    public int Pagina { get; set; } = 1;
}

public sealed class PostulantesViewModel
{
    public PostulantesFiltro Filtro { get; set; } = new();
    public long Total { get; set; }
    public long Hoy { get; set; }
    public long Proximas { get; set; }
    public long Anteriores { get; set; }
    public int Pagina { get; set; } = 1;
    public const int TamanoPagina = 25;
    public long Paginas => Math.Max(1L, (Total + TamanoPagina - 1) / TamanoPagina);
    public List<PostulanteSeleccionFila> Filas { get; } = new();
    public List<PostulanteSeleccionOpcion> Reclutadores { get; } = new();
    public List<PostulanteSeleccionOpcion> Puestos { get; } = new();
    public List<PostulanteSeleccionOpcion> Empresas { get; } = new();
}

public sealed class PostulanteSeleccionOpcion
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
}

public sealed class PostulanteSeleccionFila
{
    public int IdPostulante { get; set; }
    public long IdEntrevista { get; set; }
    public string Nombre { get; set; } = "";
    public string Documento { get; set; } = "";
    public string Celular { get; set; } = "";
    public string Puesto { get; set; } = "";
    public string Reclutador { get; set; } = "";
    public DateTime FechaEntrevista { get; set; }
    public string Modalidad { get; set; } = "";
    public string Empresa { get; set; } = "";
    public string Direccion { get; set; } = "";
    public string Estado { get; set; } = "";
    public string Observaciones { get; set; } = "";
    public int? Edad { get; set; }
    public string Distrito { get; set; } = "";
    public string Procedencia { get; set; } = "";
    public string DetalleProcedencia { get; set; } = "";
    public string Area { get; set; } = "";
    public string Experiencia { get; set; } = "";
    public int? ExperienciaMesesMin { get; set; }
    public int? ExperienciaMesesMax { get; set; }
    public bool? ActualmenteTrabaja { get; set; }
    public decimal? PretensionSalarial { get; set; }
    public string Disponibilidad { get; set; } = "";
    public string CursoSucamec { get; set; } = "";
    public bool? LicenciaL4 { get; set; }
    public int NumeroIntento { get; set; }
    public DateTime FechaHoraLlamada { get; set; }
    public string ResultadoLlamada { get; set; } = "";
    public bool? Interes { get; set; }
    public DateTime? ProximaLlamada { get; set; }
}

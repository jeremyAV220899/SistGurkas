using System;
using System.Data;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SistGurkas.Models.RRHH.Seleccion;
using SistGurkas.Services.Seguridad;

namespace SistGurkas.Controllers;

[Authorize]
[Route("RRHH/Seleccion/Postulantes")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PostulantesController : Controller
{
    private readonly IConfiguration config;
    private readonly ILogger<PostulantesController> logger;
    private const string Vista = "~/Views/RRHH/Seleccion/Postulantes/Index.cshtml";
    public PostulantesController(IConfiguration config, ILogger<PostulantesController> logger)
    { this.config = config; this.logger = logger; }

    [HttpGet("")]
    public Task<IActionResult> Index(CancellationToken ct) => Consultar(new PostulantesFiltro(), ct);

    // La búsqueda de DNI/celular va en el cuerpo, no como parámetro de la URL.
    [HttpPost("")]
    [ActionName("Index")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Filtrar([FromForm] PostulantesFiltro filtro, CancellationToken ct) => Consultar(filtro, ct);

    private async Task<IActionResult> Consultar(PostulantesFiltro filtro, CancellationToken ct)
    {
        var acceso = await PermisosService.LeerAccesoAsync(HttpContext, config, logger);
        if (acceso.ErrorConsulta) return StatusCode(503);
        if (!acceso.Tiene(PermisosService.PostulantesSeleccion)) return StatusCode(403);
        var usuario = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(usuario) || usuario.Length > 80 ||
            !int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) || id <= 0) return StatusCode(403);
        filtro.Buscar = filtro.Buscar?.Trim();
        filtro.Modalidad = string.IsNullOrWhiteSpace(filtro.Modalidad) ? null : filtro.Modalidad.Trim();
        if (!ModelState.IsValid || filtro.Buscar?.Length > 150 || filtro.Pagina < 1 ||
            (filtro.Modalidad != null && filtro.Modalidad != "Presencial" && filtro.Modalidad != "Virtual") ||
            filtro.Reclutador <= 0 || filtro.Puesto <= 0 || filtro.Empresa <= 0 ||
            (filtro.Desde.HasValue && filtro.Hasta.HasValue && filtro.Desde.Value.Date > filtro.Hasta.Value.Date))
            return BadRequest("Filtros no válidos. Regrese a la lista y revise los valores.");
        var vm = new PostulantesViewModel { Filtro = filtro };
        try
        {
            using var cn = new SqlConnection(config.GetConnectionString("SistGurkas") ?? throw new InvalidOperationException("Falta conexión SistGurkas."));
            await cn.OpenAsync(ct);
            using var cmd = cn.CreateCommand();
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.CommandText = "dbo.SP_SELECCION_POSTULANTES_LISTAR";
            cmd.Parameters.Add("@IdActor", SqlDbType.Int).Value = id;
            cmd.Parameters.Add("@Usuario", SqlDbType.NVarChar, 80).Value = usuario;
            cmd.Parameters.Add("@Buscar", SqlDbType.NVarChar, 150).Value = (object?)filtro.Buscar ?? DBNull.Value;
            cmd.Parameters.Add("@Reclutador", SqlDbType.Int).Value = (object?)filtro.Reclutador ?? DBNull.Value;
            cmd.Parameters.Add("@Puesto", SqlDbType.Int).Value = (object?)filtro.Puesto ?? DBNull.Value;
            cmd.Parameters.Add("@Empresa", SqlDbType.Int).Value = (object?)filtro.Empresa ?? DBNull.Value;
            cmd.Parameters.Add("@Modalidad", SqlDbType.VarChar, 20).Value = (object?)filtro.Modalidad ?? DBNull.Value;
            cmd.Parameters.Add("@Desde", SqlDbType.Date).Value = (object?)filtro.Desde?.Date ?? DBNull.Value;
            cmd.Parameters.Add("@Hasta", SqlDbType.Date).Value = (object?)filtro.Hasta?.Date ?? DBNull.Value;
            cmd.Parameters.Add("@Pagina", SqlDbType.Int).Value = filtro.Pagina;
            using var rd = await cmd.ExecuteReaderAsync(ct);
            if (!await rd.ReadAsync(ct)) throw new InvalidOperationException("Falta resumen de Selección.");
            vm.Total = rd.GetInt64(0); vm.Hoy = rd.GetInt64(1); vm.Proximas = rd.GetInt64(2);
            vm.Anteriores = rd.GetInt64(3); vm.Pagina = rd.GetInt32(4);
            if (!await rd.NextResultAsync(ct)) throw new InvalidOperationException("Faltan filas de Selección.");
            string Texto(int i) => rd.IsDBNull(i) ? "" : rd.GetString(i);
            // V15: las dos columnas se agregan al final del segundo resultset.
            var ordExperienciaMin = rd.GetOrdinal("ExperienciaMesesMin");
            var ordExperienciaMax = rd.GetOrdinal("ExperienciaMesesMax");
            while (await rd.ReadAsync(ct)) vm.Filas.Add(new PostulanteSeleccionFila {
                IdPostulante = rd.GetInt32(0), IdEntrevista = rd.GetInt64(1), Nombre = Texto(2), Documento = Texto(3),
                Celular = Texto(4), Puesto = Texto(5), Reclutador = Texto(6), FechaEntrevista = rd.GetDateTime(7),
                Modalidad = Texto(8), Empresa = Texto(9), Direccion = Texto(10), Estado = Texto(11), Observaciones = Texto(12),
                Edad = rd.IsDBNull(13) ? (int?)null : rd.GetInt32(13), Distrito = Texto(14),
                Procedencia = Texto(15), DetalleProcedencia = Texto(16), Area = Texto(17), Experiencia = Texto(18),
                ExperienciaMesesMin = rd.IsDBNull(ordExperienciaMin) ? (int?)null : rd.GetInt32(ordExperienciaMin),
                ExperienciaMesesMax = rd.IsDBNull(ordExperienciaMax) ? (int?)null : rd.GetInt32(ordExperienciaMax),
                ActualmenteTrabaja = rd.IsDBNull(19) ? (bool?)null : rd.GetBoolean(19),
                PretensionSalarial = rd.IsDBNull(20) ? (decimal?)null : rd.GetDecimal(20),
                Disponibilidad = Texto(21), CursoSucamec = Texto(22),
                LicenciaL4 = rd.IsDBNull(23) ? (bool?)null : rd.GetBoolean(23),
                NumeroIntento = rd.GetInt32(24), FechaHoraLlamada = rd.GetDateTime(25), ResultadoLlamada = Texto(26),
                Interes = rd.IsDBNull(27) ? (bool?)null : rd.GetBoolean(27),
                ProximaLlamada = rd.IsDBNull(28) ? (DateTime?)null : rd.GetDateTime(28)
            });
            foreach (var opciones in new[] { vm.Reclutadores, vm.Puestos, vm.Empresas })
            {
                if (!await rd.NextResultAsync(ct)) throw new InvalidOperationException("Falta catálogo de Selección.");
                while (await rd.ReadAsync(ct)) opciones.Add(new PostulanteSeleccionOpcion { Id = rd.GetInt32(0), Nombre = Texto(1) });
            }
            return View(Vista, vm);
        }
        catch (SqlException ex) when (ex.Number == 51901) { return StatusCode(403); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // No registrar texto SQL, filtros, documentos ni otros datos personales.
            logger.LogError("Error consultando lista de Selección. Tipo: {Tipo}", ex.GetType().Name);
            return StatusCode(503, "No se pudo consultar la lista de postulantes. Intente nuevamente o contacte al administrador.");
        }
    }
}

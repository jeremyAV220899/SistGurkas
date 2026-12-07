using System;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistGurkas.Models.RRHH.Reclutamiento;

namespace SistGurkas.Controllers;

[Authorize]
[Route("RRHH/Reclutamiento")]
public class ReclutamientoController : Controller
{
    private readonly IConfiguration _config;
    public ReclutamientoController(IConfiguration config) => _config = config;

    private SqlConnection ConexionUbigeo() => new SqlConnection(
        _config.GetConnectionString("SistGurkas")
        ?? throw new InvalidOperationException("Configura la conexión SQL del catálogo de ubigeo."));

    private const string UbigeoSql = @"FROM Distrito D
        INNER JOIN Provincia P ON D.IdProvincia = P.IdProvincia
        INNER JOIN Departamento DP ON P.IdDepartamento = DP.IdDepartamento
        WHERE D.IdEstado = 1 AND P.IdEstado = 1 AND DP.IdEstado = 1";
    private const string TextoUbigeo = "CONCAT(D.Nombre, ' - ', P.Nombre, ' - ', DP.Nombre)";

    [HttpGet("BuscarDistritos")]
    public async Task<IActionResult> BuscarDistritos(string? q, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(UsuarioId)) return Forbid();
        q = q?.Trim();
        if (string.IsNullOrEmpty(q) || q.Length < 2 || q.Length > 100)
            return Json(new { results = Array.Empty<object>() });
        using var cn = ConexionUbigeo();
        await cn.OpenAsync(ct);
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT TOP (50) D.IdDistrito, " + TextoUbigeo + " " + UbigeoSql
            + " AND " + TextoUbigeo + " COLLATE Latin1_General_CI_AI LIKE @q ESCAPE '~' ORDER BY D.Nombre, P.Nombre, DP.Nombre, D.IdDistrito";
        cmd.Parameters.Add("@q", SqlDbType.NVarChar, 202).Value = "%" + q.Replace("~", "~~").Replace("%", "~%").Replace("_", "~_").Replace("[", "~[") + "%";
        using var rd = await cmd.ExecuteReaderAsync(ct);
        var results = new List<object>();
        while (await rd.ReadAsync(ct)) results.Add(new { id = rd.GetInt32(0), text = rd.GetString(1) });
        return Json(new { results });
    }

    private async Task<string?> ObtenerDistrito(int id, CancellationToken ct)
    {
        using var cn = ConexionUbigeo();
        await cn.OpenAsync(ct);
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT " + TextoUbigeo + " " + UbigeoSql + " AND D.IdDistrito = @id";
        cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
        return await cmd.ExecuteScalarAsync(ct) as string;
    }

    // Almacenamiento temporal para validar el diseño; sustituir por servicio SQL.
    private static readonly object Gate = new();
    private static readonly List<LlamadaRegistro> Datos = new();
    private static long Secuencia;
    private string? UsuarioId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
    private static DateTime Ahora => DateTime.UtcNow.AddHours(-5); // Perú
    private const string Vista = "~/Views/RRHH/Reclutamiento/Index.cshtml";

    [HttpGet("")]
    [HttpGet("Index")]
    public IActionResult Index(string periodo = "hoy", DateTime? desde = null, DateTime? hasta = null,
        string? buscar = null, string? procedencia = null, string? resultado = null)
    {
        if (string.IsNullOrWhiteSpace(UsuarioId)) return Forbid();
        return View(Vista, Construir(periodo, desde, hasta, buscar, procedencia, resultado));
    }

    private ReclutamientoViewModel Construir(string periodo, DateTime? desde, DateTime? hasta,
        string? buscar, string? procedencia, string? resultado)
    {
        var hoy = Ahora.Date;
        var lunes = hoy.AddDays(-((int)hoy.DayOfWeek + 6) % 7);
        (DateTime d, DateTime h) = periodo switch
        {
            "ayer" => (hoy.AddDays(-1), hoy.AddDays(-1)),
            "semana" => (lunes, lunes.AddDays(6)),
            "mes" => (new DateTime(hoy.Year, hoy.Month, 1), new DateTime(hoy.Year, hoy.Month, 1).AddMonths(1).AddDays(-1)),
            "personalizado" => (desde?.Date ?? hoy, hasta?.Date ?? hoy),
            _ => (hoy, hoy)
        };
        if (h < d) { ModelState.AddModelError("", "El rango de fechas no es válido."); (d,h) = (hoy,hoy); }
        List<LlamadaRegistro> propias;
        lock (Gate) propias = Datos.Where(x => x.UsuarioId == UsuarioId).OrderByDescending(x => x.FechaHora).ThenByDescending(x => x.Id).ToList();
        var lista = propias.Where(x => x.FechaHora.Date >= d && x.FechaHora.Date <= h).ToList();
        var bitacoras = propias.GroupBy(x => x.Celular).ToDictionary(g => g.Key, g => g.ToList());
        IEnumerable<LlamadaRegistro> q = lista.GroupBy(x => x.Celular).Select(g => g.First());
        if (!string.IsNullOrWhiteSpace(buscar)) q = q.Where(x => $"{x.Nombres} {x.Apellidos} {x.Dni} {x.Celular}".Contains(buscar.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(procedencia)) q = q.Where(x => x.Procedencia == procedencia);
        if (!string.IsNullOrWhiteSpace(resultado)) q = q.Where(x => x.Resultado == resultado);
        return new ReclutamientoViewModel { Desde=d, Hasta=h, Periodo=periodo, Buscar=buscar, Procedencia=procedencia, Resultado=resultado, Usuario=User.Identity?.Name ?? "Mi usuario", PeriodoRegistros=lista, Registros=q.ToList(), Bitacoras=bitacoras };
    }

    [HttpGet("ConsultarCelular")]
    public IActionResult ConsultarCelular(string? celular)
    {
        if (string.IsNullOrWhiteSpace(UsuarioId)) return Forbid();
        if (!System.Text.RegularExpressions.Regex.IsMatch(celular ?? "", @"^9[0-9]{8}$")) return BadRequest();
        lock (Gate)
        {
            var propias = Datos.Where(x => x.UsuarioId == UsuarioId && x.Celular == celular).OrderByDescending(x => x.Id).ToList();
            return Json(new { existe = propias.Count > 0, intentos = propias.Count,
                nombre = propias.FirstOrDefault()?.Nombres, procedencia = propias.FirstOrDefault()?.Procedencia, detalleProcedencia = propias.FirstOrDefault()?.DetalleProcedencia, ultimoResultado = propias.FirstOrDefault()?.Resultado, otroUsuario = Datos.Any(x => x.Celular == celular && x.UsuarioId != UsuarioId) });
        }
    }

    private static bool RequiereFecha(string resultado) => resultado == "No contesta" || resultado == "Volver a llamar" || resultado == "Ocupado";

    [HttpPost("NuevoIntento"), ValidateAntiForgeryToken]
    public IActionResult NuevoIntento(string celular, string resultado, string? interes, DateTime? proximaLlamada, string? observaciones, string? procedencia)
    {
        if (string.IsNullOrWhiteSpace(UsuarioId)) return Forbid();
        if (resultado != "Contestó") { interes = "Pendiente"; ModelState.Remove(nameof(interes)); }
        if (!RequiereFecha(resultado))
        {
            proximaLlamada = null;
            ModelState.Remove(nameof(proximaLlamada));
        }
        if (resultado != "Contestó" && !RequiereFecha(resultado))
        {
            proximaLlamada = null; observaciones = null;
            ModelState.Remove(nameof(proximaLlamada)); ModelState.Remove(nameof(observaciones));
        }
        if (!ModelState.IsValid || !System.Text.RegularExpressions.Regex.IsMatch(celular ?? "", @"^9[0-9]{8}$") ||
            !CatalogosReclutamiento.Resultados.Contains(resultado) || !CatalogosReclutamiento.Intereses.Contains(interes) ||
            (observaciones?.Length ?? 0) > 2000 || (RequiereFecha(resultado) && !proximaLlamada.HasValue) ||
            (proximaLlamada.HasValue && proximaLlamada.Value.Date < Ahora.Date)) return BadRequest("Revisa los datos del intento.");
        lock (Gate)
        {
            var anterior = Datos.LastOrDefault(x => x.UsuarioId == UsuarioId && x.Celular == celular);
            if (anterior == null)
                return BadRequest("El número es nuevo. Registra primero la ficha del candidato.");
            if (resultado == "Contestó" && string.IsNullOrWhiteSpace(anterior.Nombres))
                return BadRequest("Completa primero la ficha del candidato.");
            Datos.Add(new LlamadaRegistro { Id = ++Secuencia, UsuarioId = UsuarioId!, FechaHora = Ahora,
                Celular = celular, Nombres = anterior?.Nombres ?? "", Apellidos = anterior?.Apellidos, Dni = anterior?.Dni,
                TipoDocumento = anterior?.TipoDocumento ?? "DNI", Edad = anterior?.Edad, IdDistrito = anterior?.IdDistrito,
                Distrito = anterior?.Distrito, Procedencia = anterior?.Procedencia ?? procedencia!, DetalleProcedencia = anterior?.DetalleProcedencia,
                Puesto = anterior?.Puesto, Experiencia = anterior?.Experiencia, ActualmenteTrabaja = anterior?.ActualmenteTrabaja,
                PretensionSalarial = anterior?.PretensionSalarial, Disponibilidad = anterior?.Disponibilidad, CursoSucamec = anterior?.CursoSucamec,
                Resultado = resultado, Interes = interes ?? "Pendiente", ProximaLlamada = proximaLlamada?.Date, Observaciones = observaciones });
        }
        TempData["Exito"] = "Intento registrado en la bitácora.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("Registrar"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Registrar([Bind(Prefix="Formulario")] RegistroLlamadaRequest q, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(UsuarioId)) return Forbid();
        if (!RequiereFecha(q.Resultado))
        {
            q.ProximaLlamada = null;
            ModelState.Remove("Formulario.ProximaLlamada");
        }
        if (q.Resultado != "Contestó")
        {
            q.TipoDocumento = "DNI"; q.Dni = null; q.Nombres = null; q.Apellidos = null;
            q.Edad = null; q.IdDistrito = null; q.Puesto = null; q.Experiencia = null;
            q.ActualmenteTrabaja = null; q.PretensionSalarial = null; q.Disponibilidad = null; q.CursoSucamec = null;
            q.Interes = "Pendiente";
            foreach (var nombre in new[] { "TipoDocumento", "Dni", "Nombres", "Apellidos", "Edad", "IdDistrito", "Puesto", "Experiencia", "ActualmenteTrabaja", "PretensionSalarial", "Disponibilidad", "CursoSucamec", "Interes" })
                ModelState.Remove("Formulario." + nombre);
            if (!RequiereFecha(q.Resultado))
            {
                q.ProximaLlamada = null; q.Observaciones = null;
                ModelState.Remove("Formulario.ProximaLlamada"); ModelState.Remove("Formulario.Observaciones");
            }
        }
        if (!string.IsNullOrWhiteSpace(q.CursoSucamec) && !CatalogosReclutamiento.CursosSucamec.Contains(q.CursoSucamec)) ModelState.AddModelError("Formulario.CursoSucamec", "Selecciona un estado válido del curso SUCAMEC.");
        if (!string.IsNullOrWhiteSpace(q.Disponibilidad) && !CatalogosReclutamiento.Disponibilidades.Contains(q.Disponibilidad)) ModelState.AddModelError("Formulario.Disponibilidad", "Selecciona una disponibilidad válida.");
        if (!CatalogosReclutamiento.Procedencias.Contains(q.Procedencia)) ModelState.AddModelError("Formulario.Procedencia", "Selecciona una procedencia válida.");
        if (!CatalogosReclutamiento.Resultados.Contains(q.Resultado)) ModelState.AddModelError("Formulario.Resultado", "Selecciona un resultado válido.");
        if (!CatalogosReclutamiento.Intereses.Contains(q.Interes)) ModelState.AddModelError("Formulario.Interes", "Selecciona un interés válido.");
        if (q.Procedencia == "Otros" && string.IsNullOrWhiteSpace(q.DetalleProcedencia)) ModelState.AddModelError("Formulario.DetalleProcedencia", "Especifica la procedencia.");
        if (RequiereFecha(q.Resultado) && !q.ProximaLlamada.HasValue) ModelState.AddModelError("Formulario.ProximaLlamada", "Indica la próxima llamada.");
        if (q.ProximaLlamada.HasValue && q.ProximaLlamada.Value.Date < Ahora.Date) ModelState.AddModelError("Formulario.ProximaLlamada", "La próxima llamada no puede ser anterior a hoy.");
        q.Distrito = null;
        if (q.IdDistrito.HasValue)
        {
            try
            {
                q.Distrito = await ObtenerDistrito(q.IdDistrito.Value, ct);
                if (q.Distrito == null) ModelState.AddModelError("Formulario.IdDistrito", "Selecciona un distrito activo del catálogo.");
            }
            catch (SqlException)
            {
                ModelState.AddModelError("Formulario.IdDistrito", "No se pudo consultar el catálogo. Intenta nuevamente.");
            }
            catch (InvalidOperationException)
            {
                ModelState.AddModelError("Formulario.IdDistrito", "La conexión al catálogo no está configurada.");
            }
        }
        if (!ModelState.IsValid) { var vm=Construir("hoy",null,null,null,null,null); vm.Formulario=q; vm.AbrirModal=true; return View(Vista,vm); }
        lock (Gate) {
        var anterior = Datos.LastOrDefault(x => x.UsuarioId == UsuarioId && x.Celular == q.Celular);
        if (anterior != null && (q.Resultado != "Contestó" || !string.IsNullOrWhiteSpace(anterior.Nombres))) { ModelState.AddModelError("Formulario.Celular", "El número ya está registrado. Utiliza Nuevo intento."); var vm=Construir("hoy",null,null,null,null,null); vm.Formulario=q; vm.AbrirModal=true; return View(Vista,vm); }
        if (anterior != null) { q.Procedencia = anterior.Procedencia; q.DetalleProcedencia = anterior.DetalleProcedencia; }
        Datos.Add(new LlamadaRegistro { Id=++Secuencia, UsuarioId=UsuarioId!, FechaHora=Ahora, TipoDocumento=q.TipoDocumento, Dni=q.Dni, Nombres=q.Nombres?.Trim(), Apellidos=q.Apellidos, Celular=q.Celular, Edad=q.Edad, IdDistrito=q.IdDistrito, Distrito=q.Distrito, Procedencia=q.Procedencia, DetalleProcedencia=q.DetalleProcedencia, Puesto=q.Puesto, Experiencia=q.Experiencia, ActualmenteTrabaja=q.ActualmenteTrabaja, PretensionSalarial=q.PretensionSalarial, Disponibilidad=q.Disponibilidad, CursoSucamec=q.CursoSucamec, Resultado=q.Resultado, Interes=q.Interes, ProximaLlamada=q.ProximaLlamada?.Date, Observaciones=q.Observaciones });
        }
        TempData["Exito"] = "Llamada registrada en memoria (prototipo).";
        return RedirectToAction(nameof(Index));
    }
}

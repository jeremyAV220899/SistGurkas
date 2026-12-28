using System;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using System.Text.Json;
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

    // V37: consulta informativa; no determina la elegibilidad del postulante.
    private const string AvisoListaNegra = "POSTULANTE EN LISTA NEGRA";
    private sealed class IncidenciaDni { public string? nombre { get; set; } public string? motivo { get; set; } public string? observacion { get; set; } public string? fecha { get; set; } }
    private async Task<List<IncidenciaDni>> ConsultarIncidenciasDni(string dni, CancellationToken ct)
    {
        using var cn = ConexionUbigeo();
        await cn.OpenAsync(ct);
        using var cmd = cn.CreateCommand();
        cmd.CommandText = @"SELECT L.ApellidosNombres, M.NombreMotivo, L.Observaciones, L.FechaRegistro
            FROM dbo.ListaNegra L LEFT JOIN dbo.MotivoListaNegra M ON M.IdMotivoListaNegra = L.IdMotivoListaNegra
            WHERE L.TipoDocumento = 'DNI' AND L.NumeroDocumento = @dni AND L.Activo = 1
            ORDER BY L.FechaRegistro DESC, L.IdListaNegra DESC";
        cmd.Parameters.Add("@dni", SqlDbType.VarChar, 12).Value = dni;
        using var rd = await cmd.ExecuteReaderAsync(ct);
        var filas = new List<IncidenciaDni>();
        while (await rd.ReadAsync(ct)) filas.Add(new IncidenciaDni {
            nombre = Convert.ToString(rd.GetValue(0)), motivo = Convert.ToString(rd.GetValue(1)),
            observacion = Convert.ToString(rd.GetValue(2)), fecha = rd.GetDateTime(3).ToString("dd/MM/yyyy")
        });
        return filas;
    }

    [HttpPost("ConsultarListaNegra"), ValidateAntiForgeryToken]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ConsultarListaNegra(string dni, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(UsuarioId)) return Forbid();
        if (string.IsNullOrEmpty(dni) || !System.Text.RegularExpressions.Regex.IsMatch(dni, "^[0-9]{8}$")) return BadRequest();
        try { return Json(await ConsultarIncidenciasDni(dni, ct)); }
        catch (SqlException) { return StatusCode(503); }
        catch (InvalidOperationException) { return StatusCode(503); }
    }

    [HttpPost("RegistrarObservacionListaNegra"), ValidateAntiForgeryToken]
    public async Task<IActionResult> RegistrarObservacionListaNegra(string dni, string celular, string? observaciones, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(UsuarioId)) return Forbid();
        if (!System.Text.RegularExpressions.Regex.IsMatch(dni ?? "", "^[0-9]{8}$") ||
            !System.Text.RegularExpressions.Regex.IsMatch(celular ?? "", "^9[0-9]{8}$") || (observaciones?.Length ?? 0) > 2000) return BadRequest();
        List<IncidenciaDni> filas;
        try { filas = await ConsultarIncidenciasDni(dni!, ct); }
        catch (SqlException) { return StatusCode(503); }
        catch (InvalidOperationException) { return StatusCode(503); }
        if (filas.Count == 0) return Conflict();
        var nota = AvisoListaNegra + " - Observación registrada; identidad y contexto por verificar.";
        foreach (var fila in filas)
            nota += "\nMotivo registrado: " + fila.motivo + " | Fecha: " + fila.fecha + "\nObservación histórica: " + fila.observacion;
        if (!string.IsNullOrWhiteSpace(observaciones)) nota += "\nObservaciones adicionales: " + observaciones.Trim();
        var resumenLista = AvisoListaNegra;
        foreach (var fila in filas)
            resumenLista += "\nMotivo: " + fila.motivo + "\nObservación: " + fila.observacion;
        var errorDatos = await CargarDatos(celular, ct);
        if (errorDatos != null) return errorDatos;
        if (OtroUsuario) return BloqueoCelular(celular!, true);
        {
            var anterior = Datos.OrderByDescending(x => x.Id).FirstOrDefault(x => x.Celular == celular);
            if (anterior != null && (!anterior.PuedeReintentar || anterior.SoloObservacionListaNegra)) return Conflict();
            var nuevo = new LlamadaRegistro {
                TipoDocumento = "DNI", Dni = dni, Celular = celular!, Nombres = filas[0].nombre,
                Procedencia = anterior?.Procedencia ?? "", DetalleProcedencia = anterior?.DetalleProcedencia,
                ExperienciaMesesMin = anterior?.ExperienciaMesesMin, ExperienciaMesesMax = anterior?.ExperienciaMesesMax,
                Resultado = "Contestó", Observaciones = nota, ResumenObservacionListaNegra = resumenLista, SoloObservacionListaNegra = true };
            var errorGuardar = await GuardarGestion(nuevo, anterior?.Id ?? 0L, "A", ct);
            if (errorGuardar != null) return errorGuardar;
        }
        TempData["Exito"] = "Observación registrada en la bitácora. La postulación puede continuar.";
        return Json(new { ok = true });
    }

    [HttpGet("CatalogoEmpresasEntrevista")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> CatalogoEmpresasEntrevista(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(UsuarioId)) return Forbid();
        try
        {
            using var cn = ConexionUbigeo();
            await cn.OpenAsync(ct);
            using var cmd = cn.CreateCommand();
            cmd.CommandText = "SELECT IdEmpresa, NombreEmpresa, Direccion FROM dbo.Empresa WHERE IdEstado = 1 ORDER BY NombreEmpresa, IdEmpresa";
            using var rd = await cmd.ExecuteReaderAsync(ct);
            var empresas = new List<object>();
            while (await rd.ReadAsync(ct)) empresas.Add(new { id = Convert.ToInt32(rd.GetValue(0)), nombre = rd.IsDBNull(1) ? "" : Convert.ToString(rd.GetValue(1)), direccion = rd.IsDBNull(2) ? "" : Convert.ToString(rd.GetValue(2)) });
            return Json(empresas);
        }
        catch (SqlException) { return StatusCode(503, "No se pudo consultar el catálogo de empresas."); }
        catch (InvalidOperationException) { return StatusCode(503, "La conexión del catálogo no está disponible."); }
    }

    private async Task<(string Nombre, string Direccion)?> ObtenerEmpresaEntrevista(int id, CancellationToken ct)
    {
        using var cn = ConexionUbigeo();
        await cn.OpenAsync(ct);
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT NombreEmpresa, Direccion FROM dbo.Empresa WHERE IdEmpresa = @id AND IdEstado = 1";
        cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
        using var rd = await cmd.ExecuteReaderAsync(ct);
        if (!await rd.ReadAsync(ct)) return null;
        var nombre = rd.IsDBNull(0) ? "" : Convert.ToString(rd.GetValue(0)) ?? "";
        var direccion = rd.IsDBNull(1) ? "" : Convert.ToString(rd.GetValue(1)) ?? "";
        return (nombre, direccion);
    }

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

    private const string CatalogoLaboralSql = @"FROM dbo.Puesto p
        INNER JOIN dbo.Area a ON a.IdArea = p.IdArea
        WHERE a.Activo = 1 AND a.Disponible = 1 AND p.Activo = 1 AND p.Disponible = 1";

    [HttpGet("CatalogoLaboral")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> CatalogoLaboral(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(UsuarioId)) return Forbid();
        using var cn = ConexionUbigeo();
        await cn.OpenAsync(ct);
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT a.IdArea, a.NombreArea, p.IdPuesto, p.NombrePuesto " + CatalogoLaboralSql
            + " ORDER BY a.NombreArea, p.NombrePuesto, p.IdPuesto";
        using var rd = await cmd.ExecuteReaderAsync(ct);
        var puestos = new List<object>();
        while (await rd.ReadAsync(ct)) puestos.Add(new { idArea = rd.GetInt32(0), area = rd.GetString(1), idPuesto = rd.GetInt32(2), puesto = rd.GetString(3) });
        return Json(puestos);
    }

    private async Task<(string Area, string Puesto)?> ObtenerPuestoDisponible(int idArea, int idPuesto, CancellationToken ct)
    {
        using var cn = ConexionUbigeo();
        await cn.OpenAsync(ct);
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT a.NombreArea, p.NombrePuesto " + CatalogoLaboralSql + " AND a.IdArea = @area AND p.IdPuesto = @puesto";
        cmd.Parameters.Add("@area", SqlDbType.Int).Value = idArea;
        cmd.Parameters.Add("@puesto", SqlDbType.Int).Value = idPuesto;
        using var rd = await cmd.ExecuteReaderAsync(ct);
        if (await rd.ReadAsync(ct)) return (rd.GetString(0), rd.GetString(1));
        return null;
    }

    private async Task<List<(string Nombre, bool Activo)>> ObtenerProcedencias(CancellationToken ct, bool soloActivas = false)
    {
        using var cn = ConexionUbigeo();
        await cn.OpenAsync(ct);
        using var cmd = cn.CreateCommand();
        cmd.CommandText = soloActivas
            ? "SELECT NombreProcedencia, Activo FROM dbo.Procedencia WHERE Activo = 1 ORDER BY IdProcedencia ASC"
            : "SELECT NombreProcedencia, Activo FROM dbo.Procedencia ORDER BY IdProcedencia ASC";
        using var rd = await cmd.ExecuteReaderAsync(ct);
        var lista = new List<(string Nombre, bool Activo)>();
        while (await rd.ReadAsync(ct)) lista.Add((rd.GetString(0), rd.GetBoolean(1)));
        return lista;
    }

    [HttpGet("CatalogoProcedencias")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> CatalogoProcedencias(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(UsuarioId)) return Forbid();
        try
        {
            return Json((await ObtenerProcedencias(ct, soloActivas: true)).Where(p => p.Activo).Select(p => p.Nombre).ToList());
        }
        catch (SqlException) { return StatusCode(503, "No se pudo consultar el catálogo de procedencias."); }
        catch (InvalidOperationException) { return StatusCode(503, "La conexión del catálogo no está disponible."); }
    }

    private async Task<List<(string Nombre, bool Activo)>?> CargarProcedenciasParaVista(CancellationToken ct)
    {
        try { return await ObtenerProcedencias(ct); }
        catch (SqlException) { return null; }
        catch (InvalidOperationException) { return null; }
    }

    // V49: los datos pertenecen únicamente a esta instancia del controlador (una solicitud).
    // La identidad SQL se obtiene del nombre autenticado, igual que en Metas V48.
    private readonly List<LlamadaRegistro> Datos = new();
    private bool OtroUsuario;
    private string? NombreReclutador, UsuarioReclutador;
    private DateTime? FechaRegistroReclutador;

    private IActionResult BloqueoCelular(string celular, bool ajax)
    {
        if (ajax) return Conflict(new { otroUsuario = true, reclutador = NombreReclutador, usuarioReclutador = UsuarioReclutador, fechaRegistro = FechaRegistroReclutador?.ToString("dd/MM/yyyy HH:mm:ss") });
        TempData["CelularBloqueado"] = celular;
        return RedirectToAction(nameof(Index));
    }

    private static string? Texto(SqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);
    private static DateTime? Fecha(SqlDataReader r, int i) => r.IsDBNull(i) ? (DateTime?)null : r.GetDateTime(i);
    private static void Parametro(SqlCommand cmd, string nombre, SqlDbType tipo, object? valor, int longitud = 0)
    {
        var p = longitud == 0 ? cmd.Parameters.Add(nombre, tipo) : cmd.Parameters.Add(nombre, tipo, longitud);
        p.Value = valor ?? DBNull.Value;
    }

    private IActionResult ErrorPersistencia(SqlException ex)
    {
        if (ex.Number == 51001) return Forbid();
        if (ex.Number == 51002 || ex.Number == 51004 || ex.Number == 2601 || ex.Number == 2627)
            return Conflict("El contacto cambió o ya fue registrado. Consulta su historial nuevamente.");
        if (ex.Number == 51003) return BadRequest("Revisa los datos y la vigencia de los catálogos.");
        return StatusCode(503, "No se pudo completar la operación en la base de datos. Consulta el historial antes de volver a intentar.");
    }

    private async Task<IActionResult?> CargarDatos(string? celular, CancellationToken ct)
    {
        var usuario = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(UsuarioId) || string.IsNullOrWhiteSpace(usuario) || usuario.Length > 80) return Forbid();
        try
        {
            using var cn = ConexionUbigeo();
            await cn.OpenAsync(ct);
            using var cmd = new SqlCommand("dbo.SP_Postulante_Consultar", cn) { CommandType = CommandType.StoredProcedure };
            Parametro(cmd, "@Usuario", SqlDbType.NVarChar, usuario, 80);
            Parametro(cmd, "@Celular", SqlDbType.VarChar, celular, 9);
            using var rd = await cmd.ExecuteReaderAsync(ct);
            var propias = new List<LlamadaRegistro>();
            while (await rd.ReadAsync(ct))
            {
                var x = JsonSerializer.Deserialize<LlamadaRegistro>(rd.GetString(0))
                    ?? throw new InvalidOperationException("Ficha histórica no disponible.");
                x.Id = rd.GetInt64(1);
                x.UsuarioId = UsuarioId!;
                x.Celular = rd.GetString(2);
                x.FechaHora = rd.GetDateTime(3);
                x.Resultado = rd.GetString(4);
                x.Interes = rd.IsDBNull(5) ? null : rd.GetBoolean(5) ? "Sí" : "No";
                x.ProximaLlamada = Fecha(rd, 6);
                x.Observaciones = Texto(rd, 7);
                x.SoloObservacionListaNegra = rd.GetBoolean(8);
                x.ResumenObservacionListaNegra = Texto(rd, 9);
                x.FechaEntrevista = Fecha(rd, 10);
                x.TipoEntrevista = Texto(rd, 11);
                x.IdEmpresaEntrevista = rd.IsDBNull(12) ? (int?)null : rd.GetInt32(12);
                x.NombreEmpresaEntrevista = Texto(rd, 13);
                x.DireccionEntrevista = Texto(rd, 14);
                // V59: columnas anexas de lectura, independientes de la ficha histórica.
                // Compatible con el contrato anterior si aún no se ha actualizado el SP.
                if (rd.FieldCount >= 17 && rd.GetName(15) == "ExperienciaActualMesesMin" && rd.GetName(16) == "ExperienciaActualMesesMax")
                {
                    x.ExperienciaActualMesesMin = rd.IsDBNull(15) ? (int?)null : rd.GetInt32(15);
                    x.ExperienciaActualMesesMax = rd.IsDBNull(16) ? (int?)null : rd.GetInt32(16);
                }
                propias.Add(x);
            }
            OtroUsuario = await rd.NextResultAsync(ct) && await rd.ReadAsync(ct) && rd.GetBoolean(0);
            NombreReclutador = OtroUsuario ? Texto(rd, 1) : null;
            UsuarioReclutador = OtroUsuario ? Texto(rd, 2) : null;
            FechaRegistroReclutador = OtroUsuario ? Fecha(rd, 3) : null;
            Datos.Clear(); Datos.AddRange(propias);
            return null;
        }
        catch (SqlException ex) { return ErrorPersistencia(ex); }
        catch (JsonException) { return StatusCode(503, "No se pudo leer la ficha histórica."); }
        catch (InvalidOperationException) { return StatusCode(503, "No se pudo consultar el registro de llamadas."); }
    }

    private async Task<IActionResult?> GuardarGestion(LlamadaRegistro x, long idAnterior, string modo, CancellationToken ct)
    {
        var usuario = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(UsuarioId) || string.IsNullOrWhiteSpace(usuario) || usuario.Length > 80) return Forbid();
        // Sólo la ficha se versiona; las observaciones y datos de cada llamada se almacenan en columnas propias.
        var ficha = JsonSerializer.Serialize(new { x.TipoDocumento, x.Dni, x.Nombres, x.Apellidos, x.Edad,
            x.IdDistrito, x.Distrito, x.Procedencia, x.DetalleProcedencia, x.IdArea, x.IdPuesto, x.Area, x.Puesto,
            x.Experiencia, x.ActualmenteTrabaja, x.PretensionSalarial, x.Disponibilidad, x.CursoSucamec, x.LicenciaL4 });
        // Mantener la representación histórica anterior cuando no existe duración estructurada.
        if (x.ExperienciaMesesMin.HasValue && x.ExperienciaMesesMax.HasValue)
        {
            var objeto = System.Text.Json.Nodes.JsonNode.Parse(ficha)!.AsObject();
            objeto["ExperienciaMesesMin"] = x.ExperienciaMesesMin.Value;
            objeto["ExperienciaMesesMax"] = x.ExperienciaMesesMax.Value;
            ficha = objeto.ToJsonString();
        }
        try
        {
            using var cn = ConexionUbigeo();
            await cn.OpenAsync(ct);
            using var cmd = new SqlCommand("dbo.SP_Postulante_GuardarGestion", cn) { CommandType = CommandType.StoredProcedure };
            Parametro(cmd, "@Usuario", SqlDbType.NVarChar, usuario, 80);
            Parametro(cmd, "@Modo", SqlDbType.Char, modo, 1);
            Parametro(cmd, "@Celular", SqlDbType.VarChar, x.Celular, 9);
            Parametro(cmd, "@IdAnterior", SqlDbType.BigInt, idAnterior);
            Parametro(cmd, "@Ficha", SqlDbType.NVarChar, ficha, -1);
            Parametro(cmd, "@Resultado", SqlDbType.NVarChar, x.Resultado, 30);
            Parametro(cmd, "@Interes", SqlDbType.Bit, x.Interes == "Sí" ? true : x.Interes == "No" ? (bool?)false : null);
            Parametro(cmd, "@ProximaLlamada", SqlDbType.Date, x.ProximaLlamada);
            Parametro(cmd, "@Observaciones", SqlDbType.NVarChar, x.Observaciones, -1);
            Parametro(cmd, "@SoloObservacionListaNegra", SqlDbType.Bit, x.SoloObservacionListaNegra);
            Parametro(cmd, "@ResumenObservacionListaNegra", SqlDbType.NVarChar, x.ResumenObservacionListaNegra, -1);
            Parametro(cmd, "@FechaEntrevista", SqlDbType.Date, x.FechaEntrevista);
            Parametro(cmd, "@TipoEntrevista", SqlDbType.VarChar, x.TipoEntrevista, 20);
            Parametro(cmd, "@IdEmpresaEntrevista", SqlDbType.Int, x.IdEmpresaEntrevista);
            Parametro(cmd, "@NombreEmpresaEntrevista", SqlDbType.NVarChar, x.NombreEmpresaEntrevista, 250);
            Parametro(cmd, "@DireccionEntrevista", SqlDbType.NVarChar, x.DireccionEntrevista, 500);
            await cmd.ExecuteNonQueryAsync(ct);
            return null;
        }
        catch (SqlException ex) when (ex.Number == 51004 || ex.Number == 2601 || ex.Number == 2627)
        {
            // Reconsultar después del rollback para identificar al propietario confirmado.
            var error = await CargarDatos(x.Celular, ct);
            if (error != null) return error;
            if (OtroUsuario) return BloqueoCelular(x.Celular, modo == "A");
            return ErrorPersistencia(ex);
        }
        catch (SqlException ex) { return ErrorPersistencia(ex); }
        catch (InvalidOperationException) { return StatusCode(503, "No se pudo guardar el registro. Consulta el historial antes de volver a intentar."); }
    }

    private string? UsuarioId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
    private static DateTime Ahora => DateTime.UtcNow.AddHours(-5); // Perú
    private const string Vista = "~/Views/RRHH/Reclutamiento/Index.cshtml";

    [HttpGet("")]
    [HttpGet("Index")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(string periodo = "hoy", DateTime? desde = null, DateTime? hasta = null,
        string? buscar = null, string? procedencia = null, string? resultado = null)
    {
        if (string.IsNullOrWhiteSpace(UsuarioId)) return Forbid();
        var errorDatos = await CargarDatos(null, HttpContext.RequestAborted);
        if (errorDatos != null) return errorDatos;
        var catalogo = await CargarProcedenciasParaVista(HttpContext.RequestAborted);
        var vm = Construir(periodo, desde, hasta, buscar, procedencia, resultado, catalogo);
        await CargarMetasVigentes(vm, HttpContext.RequestAborted);
        return View(Vista, vm);
    }

    // V48: consulta de solo lectura de metas vigentes; misma identidad que el mantenedor.
    private async Task CargarMetasVigentes(ReclutamientoViewModel vm, CancellationToken ct)
    {
        var usuario = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(usuario) || usuario.Length > 80) { vm.ErrorMetas = true; return; }
        try
        {
            using var cn = ConexionUbigeo();
            await cn.OpenAsync(ct);
            using var cmd = cn.CreateCommand();
            cmd.CommandText = @"SELECT TOP(2) u.IdUsuario,
 CASE WHEN d.ActivoDia=1 THEN COALESCE(ed.MetaLlamadasDia,d.MetaLlamadasDia) END AS MetaLlamadasDia,
 CASE WHEN d.ActivoDia=1 THEN COALESCE(ed.MetaCitadosDia,d.MetaCitadosDia) END AS MetaCitadosDia,
 CASE WHEN a.ActivoMes=1 THEN COALESCE(em.MetaCitadosMes,a.MetaCitadosMes) END AS MetaCitadosMes,
 CASE WHEN d.ActivoDia=1 AND ed.IdExcepcion IS NOT NULL THEN 'Excepcion' WHEN d.ActivoDia=1 THEN 'Habitual' ELSE 'Sin meta' END AS OrigenDia,
 CASE WHEN a.ActivoMes=1 AND em.IdExcepcion IS NOT NULL THEN 'Excepcion' WHEN a.ActivoMes=1 THEN 'Habitual' ELSE 'Sin meta' END AS OrigenMes
FROM dbo.T_USUARIO u
LEFT JOIN dbo.MetasLlamadas m ON m.IdUsuario=u.IdUsuario
OUTER APPLY (SELECT TOP(1) b.ActivoDia,b.MetaLlamadasDia,b.MetaCitadosDia FROM dbo.MetasLlamadasBitacora b WHERE b.IdUsuario=m.IdUsuario AND b.VigenciaDia<=@Fecha ORDER BY b.VigenciaDia DESC,b.IdMovimiento DESC) d
OUTER APPLY (SELECT TOP(1) b.ActivoMes,b.MetaCitadosMes FROM dbo.MetasLlamadasBitacora b WHERE b.IdUsuario=m.IdUsuario AND b.VigenciaMes<=@Mes ORDER BY b.VigenciaMes DESC,b.IdMovimiento DESC) a
OUTER APPLY (SELECT TOP(1) e.IdExcepcion,e.MetaLlamadasDia,e.MetaCitadosDia FROM dbo.MetasLlamadasExcepcion e WHERE e.IdUsuario=m.IdUsuario AND e.Tipo='D' AND @Fecha BETWEEN e.FechaInicio AND e.FechaFin AND (e.FechaCancelacion IS NULL OR @Fecha<e.FechaCancelacion) ORDER BY e.IdExcepcion DESC) ed
OUTER APPLY (SELECT TOP(1) e.IdExcepcion,e.MetaCitadosMes FROM dbo.MetasLlamadasExcepcion e WHERE e.IdUsuario=m.IdUsuario AND e.Tipo='M' AND @Mes BETWEEN e.FechaInicio AND e.FechaFin AND (e.FechaCancelacion IS NULL OR @Mes<e.FechaCancelacion) ORDER BY e.IdExcepcion DESC) em
WHERE u.Usuario=@usuario AND u.Estado=1 AND u.Bloqueado=0;
";
            cmd.Parameters.Add("@usuario", SqlDbType.NVarChar, 80).Value = usuario;
            cmd.Parameters.Add("@Fecha", SqlDbType.Date).Value = vm.FechaMetas.Date;
            cmd.Parameters.Add("@Mes", SqlDbType.Date).Value = new DateTime(vm.FechaMetas.Year, vm.FechaMetas.Month, 1);
            using var rd = await cmd.ExecuteReaderAsync(ct);
            if (!await rd.ReadAsync(ct)) { vm.ErrorMetas = true; return; }
            var llamadas = rd.IsDBNull(1) ? (int?)null : rd.GetInt32(1);
            var citados = rd.IsDBNull(2) ? (int?)null : rd.GetInt32(2);
            var mensual = rd.IsDBNull(3) ? (int?)null : rd.GetInt32(3);
            if (await rd.ReadAsync(ct)) { vm.ErrorMetas = true; return; }
            vm.MetaLlamadas = llamadas;
            vm.MetaCitados = citados;
            vm.MetaCitadosMes = mensual;
        }
        catch (SqlException) { vm.ErrorMetas = true; }
        catch (InvalidOperationException) { vm.ErrorMetas = true; }
    }

    private ReclutamientoViewModel Construir(string periodo, DateTime? desde, DateTime? hasta,
        string? buscar, string? procedencia, string? resultado, List<(string Nombre, bool Activo)>? catalogo)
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
        var propias = Datos.OrderByDescending(x => x.FechaHora).ThenByDescending(x => x.Id).ToList();
        // Metas por usuario autenticado, independientes del filtro del listado.
        var llamadasHoy = propias.Where(x => x.FechaHora.Date == hoy).ToList();
        var citadosHoy = llamadasHoy.Where(x => x.FechaEntrevista.HasValue && x.Resultado == "Contestó" && x.Interes == "Sí" && !x.SoloObservacionListaNegra)
            .Select(x => string.IsNullOrWhiteSpace(x.Dni) ? "CEL:" + x.Celular : x.TipoDocumento + ":" + x.Dni.Trim().ToUpperInvariant())
            .Distinct(StringComparer.Ordinal).Count();
        var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);
        var citadosMes = propias.Where(x => x.FechaHora.Date >= inicioMes && x.FechaHora.Date < inicioMes.AddMonths(1)).Where(x => x.FechaEntrevista.HasValue && x.Resultado == "Contestó" && x.Interes == "Sí" && !x.SoloObservacionListaNegra)
            .Select(x => string.IsNullOrWhiteSpace(x.Dni) ? "CEL:" + x.Celular : x.TipoDocumento + ":" + x.Dni.Trim().ToUpperInvariant())
            .Distinct(StringComparer.Ordinal).Count();
        var lista = propias.Where(x => x.FechaHora.Date >= d && x.FechaHora.Date <= h).ToList();
        var bitacoras = propias.GroupBy(x => x.Celular).ToDictionary(g => g.Key, g => g.ToList());
        IEnumerable<LlamadaRegistro> q = lista.GroupBy(x => x.Celular).Select(g => g.First());
        if (!string.IsNullOrWhiteSpace(buscar)) q = q.Where(x => $"{x.Nombres} {x.Apellidos} {x.Dni} {x.Celular}".Contains(buscar.Trim(), StringComparison.OrdinalIgnoreCase));
        if (procedencia == "__sin_procedencia") q = q.Where(x => string.IsNullOrWhiteSpace(x.Procedencia));
        else if (!string.IsNullOrWhiteSpace(procedencia)) q = q.Where(x => x.Procedencia == procedencia);
        if (resultado == "__observacion_lista") q = q.Where(x => x.SoloObservacionListaNegra);
        else if (!string.IsNullOrWhiteSpace(resultado)) q = q.Where(x => x.Resultado == resultado);
        var nombresCatalogo = catalogo?.Select(p => p.Nombre) ?? Enumerable.Empty<string>();
        var historicas = propias.Select(x => x.Procedencia).Where(x => !string.IsNullOrWhiteSpace(x));
        var filtroProcedencias = nombresCatalogo.Concat(historicas).Distinct(StringComparer.Ordinal).ToList();
        if (!string.IsNullOrWhiteSpace(procedencia) && procedencia != "__sin_procedencia" && !filtroProcedencias.Contains(procedencia)) filtroProcedencias.Add(procedencia);
        return new ReclutamientoViewModel { FechaMetas=hoy, LlamadasHoy=llamadasHoy.Where(x => !string.IsNullOrWhiteSpace(x.Celular)).Select(x => x.Celular.Trim()).Distinct(StringComparer.Ordinal).Count(), CitadosHoy=citadosHoy, CitadosMes=citadosMes, ProcedenciasFiltro=filtroProcedencias, ProcedenciasActivas=catalogo?.Where(p => p.Activo).Select(p => p.Nombre).ToList() ?? new List<string>(), Desde=d, Hasta=h, Periodo=periodo, Buscar=buscar, Procedencia=procedencia, Resultado=resultado, Usuario=User.Identity?.Name ?? "Mi usuario", PeriodoRegistros=lista, Registros=q.ToList(), Bitacoras=bitacoras };
    }

    [HttpGet("ConsultarCelular")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ConsultarCelular(string? celular, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(UsuarioId)) return Forbid();
        if (!System.Text.RegularExpressions.Regex.IsMatch(celular ?? "", @"^9[0-9]{8}$")) return BadRequest();
        var errorDatos = await CargarDatos(celular, ct);
        if (errorDatos != null) return errorDatos;
        {
            var propias = Datos.OrderByDescending(x => x.Id).ToList();
            return Json(new { existe = propias.Count > 0, intentos = propias.Count,
                puedeReintentar = propias.FirstOrDefault()?.PuedeReintentar ?? false,
                soloObservacion = propias.FirstOrDefault()?.SoloObservacionListaNegra ?? false,
                puedeCitar = propias.FirstOrDefault()?.PuedeCitar ?? false,
                entrevista = propias.FirstOrDefault()?.EntrevistaVigente?.ToString("dd/MM/yyyy"),
                historial = propias.Select(x => new { fecha = x.FechaHora.ToString("dd/MM/yyyy HH:mm:ss"), resultado = x.Resultado, observaciones = x.ResumenObservacionListaNegra ?? x.Observaciones, interes = x.Interes, proxima = x.ProximaLlamada?.ToString("dd/MM/yyyy") }).ToList(),
                fichaCompleta = propias.FirstOrDefault() is LlamadaRegistro ficha && !string.IsNullOrWhiteSpace(ficha.Nombres) && !string.IsNullOrWhiteSpace(ficha.Dni) && !string.IsNullOrWhiteSpace(ficha.Apellidos) && ficha.IdPuesto.HasValue,
                documento = propias.FirstOrDefault()?.Dni, apellidos = propias.FirstOrDefault()?.Apellidos,
                nombre = propias.FirstOrDefault()?.Nombres, procedencia = propias.FirstOrDefault()?.Procedencia, detalleProcedencia = propias.FirstOrDefault()?.DetalleProcedencia, ultimoResultado = propias.FirstOrDefault()?.Resultado, otroUsuario = OtroUsuario, reclutador = NombreReclutador, usuarioReclutador = UsuarioReclutador, fechaRegistro = FechaRegistroReclutador?.ToString("dd/MM/yyyy HH:mm:ss") });
        }
    }

    private static bool RequiereFecha(string resultado) => resultado == "No contesta" || resultado == "Volver a llamar" || resultado == "Ocupado";

    [HttpPost("NuevoIntento"), ValidateAntiForgeryToken]
    public async Task<IActionResult> NuevoIntento(string celular, string resultado, string? interes, DateTime? proximaLlamada, string? observaciones, string? procedencia, DateTime? fechaEntrevista, string? tipoEntrevista, int? idEmpresaEntrevista, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(UsuarioId)) return Forbid();
        if (resultado != "Contestó") { interes = null; ModelState.Remove(nameof(interes)); }
        if (resultado != "Contestó" || interes != "Sí") { fechaEntrevista = null; tipoEntrevista = null; ModelState.Remove(nameof(fechaEntrevista)); ModelState.Remove(nameof(tipoEntrevista)); }
        else if (!fechaEntrevista.HasValue || fechaEntrevista.Value.Date < Ahora.Date) return BadRequest("Indica una fecha de entrevista desde hoy.");
        if (resultado == "Contestó" && interes == "Sí" && tipoEntrevista != "Presencial" && tipoEntrevista != "Virtual") return BadRequest("Selecciona el tipo de entrevista.");
        (string Nombre, string Direccion)? empresaEntrevista = null;
        if (resultado == "Contestó" && interes == "Sí" && tipoEntrevista == "Presencial")
        {
            if (idEmpresaEntrevista.GetValueOrDefault() <= 0) return BadRequest("Selecciona la empresa de entrevista.");
            try { empresaEntrevista = await ObtenerEmpresaEntrevista(idEmpresaEntrevista.Value, ct); }
            catch (SqlException) { return StatusCode(503, "No se pudo consultar la empresa."); }
            catch (InvalidOperationException) { return StatusCode(503, "La conexión del catálogo no está disponible."); }
            if (!empresaEntrevista.HasValue || string.IsNullOrWhiteSpace(empresaEntrevista.Value.Nombre) || string.IsNullOrWhiteSpace(empresaEntrevista.Value.Direccion)) return BadRequest("Selecciona una empresa con dirección registrada.");
        }
        else { idEmpresaEntrevista = null; ModelState.Remove(nameof(idEmpresaEntrevista)); }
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
            !CatalogosReclutamiento.ResultadosRegistro.Contains(resultado) || (resultado == "Contestó" && !CatalogosReclutamiento.Intereses.Contains(interes)) ||
            (resultado == "Contestó" && interes == "No" && string.IsNullOrWhiteSpace(observaciones)) || (observaciones?.Length ?? 0) > 2000 || (RequiereFecha(resultado) && !proximaLlamada.HasValue) ||
            (proximaLlamada.HasValue && proximaLlamada.Value.Date < Ahora.Date)) return BadRequest("Revisa los datos del intento.");
        var errorDatos = await CargarDatos(celular, ct);
        if (errorDatos != null) return errorDatos;
        if (OtroUsuario) return BloqueoCelular(celular!, false);
        {
            var anterior = Datos.OrderByDescending(x => x.Id).FirstOrDefault(x => x.Celular == celular);
            if (anterior == null)
                return BadRequest("El número es nuevo. Registra primero la ficha del candidato.");
            if (!anterior.PuedeReintentar) return BadRequest("El contacto ya está finalizado. No admite nuevos intentos.");
            if (resultado == "Contestó" && interes == "Sí" && (string.IsNullOrWhiteSpace(anterior.Nombres) || string.IsNullOrWhiteSpace(anterior.Dni) || string.IsNullOrWhiteSpace(anterior.Apellidos) || !anterior.IdPuesto.HasValue))
                return BadRequest("Completa primero la ficha del candidato.");
            var nuevo = new LlamadaRegistro {
                Celular = celular, Nombres = anterior?.Nombres ?? "", Apellidos = anterior?.Apellidos, Dni = anterior?.Dni,
                TipoDocumento = anterior?.TipoDocumento ?? "DNI", Edad = anterior?.Edad, IdDistrito = anterior?.IdDistrito,
                Distrito = anterior?.Distrito, Procedencia = anterior?.Procedencia ?? procedencia!, DetalleProcedencia = anterior?.DetalleProcedencia,
                IdArea = anterior?.IdArea, IdPuesto = anterior?.IdPuesto, Area = anterior?.Area, Puesto = anterior?.Puesto, Experiencia = anterior?.Experiencia, ExperienciaMesesMin = anterior?.ExperienciaMesesMin, ExperienciaMesesMax = anterior?.ExperienciaMesesMax, ActualmenteTrabaja = anterior?.ActualmenteTrabaja,
                PretensionSalarial = anterior?.PretensionSalarial, Disponibilidad = anterior?.Disponibilidad, CursoSucamec = anterior?.CursoSucamec, LicenciaL4 = anterior?.LicenciaL4,
                Resultado = resultado, Interes = interes, ProximaLlamada = proximaLlamada?.Date, FechaEntrevista = fechaEntrevista?.Date, TipoEntrevista = tipoEntrevista, IdEmpresaEntrevista = idEmpresaEntrevista, NombreEmpresaEntrevista = empresaEntrevista?.Nombre, DireccionEntrevista = empresaEntrevista?.Direccion, Observaciones = observaciones };
            var errorGuardar = await GuardarGestion(nuevo, anterior.Id, "N", ct);
            if (errorGuardar != null) return errorGuardar;
        }
        TempData["Exito"] = "Intento registrado en la bitácora.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("Registrar"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Registrar([Bind(Prefix="Formulario")] RegistroLlamadaRequest q, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(UsuarioId)) return Forbid();
        var errorDatos = await CargarDatos(null, ct);
        if (errorDatos != null) return errorDatos;
        if (q.Resultado != "Contestó" || q.Interes != "Sí")
        {
            q.FechaEntrevista = null;
            q.TipoEntrevista = null;
            ModelState.Remove("Formulario.TipoEntrevista");
            ModelState.Remove("Formulario.FechaEntrevista");
        }
        else if (!q.FechaEntrevista.HasValue || q.FechaEntrevista.Value.Date < Ahora.Date)
            ModelState.AddModelError("Formulario.FechaEntrevista", "Indica una fecha de entrevista desde hoy.");
        if (q.Resultado == "Contestó" && q.Interes == "Sí" && q.TipoEntrevista != "Presencial" && q.TipoEntrevista != "Virtual")
            ModelState.AddModelError("Formulario.TipoEntrevista", "Selecciona el tipo de entrevista.");
        q.NombreEmpresaEntrevista = null;
        q.DireccionEntrevista = null;
        if (q.Resultado == "Contestó" && q.Interes == "Sí" && q.TipoEntrevista == "Presencial")
        {
            if (q.IdEmpresaEntrevista.GetValueOrDefault() <= 0)
                ModelState.AddModelError("Formulario.IdEmpresaEntrevista", "Selecciona la empresa de entrevista.");
            else
            {
                try
                {
                    var empresa = await ObtenerEmpresaEntrevista(q.IdEmpresaEntrevista.Value, ct);
                    if (!empresa.HasValue || string.IsNullOrWhiteSpace(empresa.Value.Nombre) || string.IsNullOrWhiteSpace(empresa.Value.Direccion))
                        ModelState.AddModelError("Formulario.IdEmpresaEntrevista", "Selecciona una empresa con dirección registrada.");
                    else { q.NombreEmpresaEntrevista = empresa.Value.Nombre; q.DireccionEntrevista = empresa.Value.Direccion; }
                }
                catch (SqlException) { ModelState.AddModelError("Formulario.IdEmpresaEntrevista", "No se pudo consultar la empresa. Intenta nuevamente."); }
                catch (InvalidOperationException) { ModelState.AddModelError("Formulario.IdEmpresaEntrevista", "La conexión del catálogo no está disponible."); }
            }
        }
        else { q.IdEmpresaEntrevista = null; ModelState.Remove("Formulario.IdEmpresaEntrevista"); }
        if (!RequiereFecha(q.Resultado))
        {
            q.ProximaLlamada = null;
            ModelState.Remove("Formulario.ProximaLlamada");
        }
        if (q.Resultado != "Contestó" || q.Interes == "No")
        {
            q.TipoDocumento = "DNI"; q.Dni = null; q.Nombres = null; q.Apellidos = null;
            q.Edad = null; q.IdDistrito = null; q.IdArea = null; q.IdPuesto = null; q.Area = null; q.Puesto = null; q.Experiencia = null;
            q.ExperienciaOpcion = null; q.ExperienciaAnios = null; q.ExperienciaMeses = null; q.ExperienciaMesesMin = null; q.ExperienciaMesesMax = null;
            q.ActualmenteTrabaja = null; q.PretensionSalarial = null; q.Disponibilidad = null; q.CursoSucamec = null; q.LicenciaL4 = null;
            if (q.Resultado != "Contestó") q.Interes = null;
            q.Procedencia = ""; q.DetalleProcedencia = null;
            ModelState.Remove("Formulario.Procedencia"); ModelState.Remove("Formulario.DetalleProcedencia");
            foreach (var nombre in new[] { "TipoDocumento", "Dni", "Nombres", "Apellidos", "Edad", "IdDistrito", "IdArea", "IdPuesto", "Area", "Puesto", "Experiencia", "ExperienciaOpcion", "ExperienciaAnios", "ExperienciaMeses", "ActualmenteTrabaja", "PretensionSalarial", "Disponibilidad", "CursoSucamec", "LicenciaL4", "Interes" })
                if (nombre != "Interes" || q.Resultado != "Contestó") ModelState.Remove("Formulario." + nombre);
            if (q.Resultado != "Contestó" && !RequiereFecha(q.Resultado))
            {
                q.ProximaLlamada = null; q.Observaciones = null;
                ModelState.Remove("Formulario.ProximaLlamada"); ModelState.Remove("Formulario.Observaciones");
            }
        }
        if (q.Resultado == "Contestó" && q.Interes == "No" && string.IsNullOrWhiteSpace(q.Observaciones)) ModelState.AddModelError("Formulario.Observaciones", "Indica el motivo de desinterés.");
        if (!string.IsNullOrWhiteSpace(q.CursoSucamec) && !CatalogosReclutamiento.CursosSucamec.Contains(q.CursoSucamec)) ModelState.AddModelError("Formulario.CursoSucamec", "Selecciona un estado válido del curso SUCAMEC.");
        if (!string.IsNullOrWhiteSpace(q.Disponibilidad) && !CatalogosReclutamiento.Disponibilidades.Contains(q.Disponibilidad)) ModelState.AddModelError("Formulario.Disponibilidad", "Selecciona una disponibilidad válida.");
        if (q.Resultado == "Contestó" && q.Interes == "Sí" && !q.LicenciaL4.HasValue && (!ModelState.TryGetValue("Formulario.LicenciaL4", out var licenciaEstado) || licenciaEstado.Errors.Count == 0)) ModelState.AddModelError("Formulario.LicenciaL4", "Indica si tiene licencia L4.");
        q.ExperienciaMesesMin = null; q.ExperienciaMesesMax = null;
        if (q.Resultado == "Contestó" && q.Interes == "Sí")
        {
            if (q.ExperienciaOpcion != "custom")
            {
                q.ExperienciaAnios = null; q.ExperienciaMeses = null;
                ModelState.Remove("Formulario.ExperienciaAnios"); ModelState.Remove("Formulario.ExperienciaMeses");
            }
            var duracion = q.ObtenerDuracionExperiencia();
            if (!duracion.HasValue)
                ModelState.AddModelError("Formulario.ExperienciaOpcion", "Selecciona un tiempo de experiencia válido. Para personalizado, completa años y meses (máximo 100 años).");
            else { q.ExperienciaMesesMin = duracion.Value.Min; q.ExperienciaMesesMax = duracion.Value.Max; }
        }
        List<(string Nombre, bool Activo)>? catalogo = null;
        if (q.Resultado == "Contestó" && q.Interes == "Sí")
        {
            catalogo = await CargarProcedenciasParaVista(ct);
            if (catalogo == null)
                ModelState.AddModelError("Formulario.Procedencia", "No se pudo consultar el catálogo de procedencias. Intenta nuevamente.");
            else if (!catalogo.Any(p => p.Activo && string.Equals(p.Nombre, q.Procedencia, StringComparison.Ordinal)))
                ModelState.AddModelError("Formulario.Procedencia", "Selecciona una procedencia habilitada para reclutamiento.");
        }
        if (!CatalogosReclutamiento.ResultadosRegistro.Contains(q.Resultado)) ModelState.AddModelError("Formulario.Resultado", "Selecciona un resultado válido.");
        if (q.Resultado == "Contestó" && !CatalogosReclutamiento.Intereses.Contains(q.Interes)) ModelState.AddModelError("Formulario.Interes", "Selecciona un interés válido.");
        if (q.Resultado == "Contestó" && q.Interes == "Sí" && q.Procedencia == "Otros" && string.IsNullOrWhiteSpace(q.DetalleProcedencia)) ModelState.AddModelError("Formulario.DetalleProcedencia", "Especifica la procedencia.");
        if (RequiereFecha(q.Resultado) && !q.ProximaLlamada.HasValue) ModelState.AddModelError("Formulario.ProximaLlamada", "Indica la próxima llamada.");
        if (q.ProximaLlamada.HasValue && q.ProximaLlamada.Value.Date < Ahora.Date) ModelState.AddModelError("Formulario.ProximaLlamada", "La próxima llamada no puede ser anterior a hoy.");
        if (q.Resultado == "Contestó" && q.Interes == "Sí")
        {
            if (!q.IdArea.HasValue || q.IdArea.Value <= 0)
                ModelState.AddModelError("Formulario.IdArea", "Selecciona un área válida.");
            if (!q.IdPuesto.HasValue || q.IdPuesto.Value <= 0)
                ModelState.AddModelError("Formulario.IdPuesto", "Selecciona un puesto válido.");
            if (q.IdArea.GetValueOrDefault() > 0 && q.IdPuesto.GetValueOrDefault() > 0)
            {
                try
                {
                    var laboral = await ObtenerPuestoDisponible(q.IdArea.Value, q.IdPuesto.Value, ct);
                    if (laboral.HasValue) { q.Area = laboral.Value.Area; q.Puesto = laboral.Value.Puesto; }
                    else ModelState.AddModelError("Formulario.IdPuesto", "El área o puesto ya no está habilitado para reclutamiento, o no corresponde al área seleccionada.");
                }
                catch (SqlException) { ModelState.AddModelError("Formulario.IdPuesto", "No se pudo consultar el catálogo laboral. Intenta nuevamente."); }
                catch (InvalidOperationException) { ModelState.AddModelError("Formulario.IdPuesto", "La conexión al catálogo laboral no está configurada."); }
            }
        }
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
        if (!ModelState.IsValid) { if (catalogo == null && (q.Resultado != "Contestó" || q.Interes != "Sí")) catalogo = await CargarProcedenciasParaVista(ct); var vm=Construir("hoy",null,null,null,null,null,catalogo); vm.Formulario=q; vm.AbrirModal=true; await CargarMetasVigentes(vm, ct); return View(Vista,vm); }
        // V37: verificar nuevamente la coincidencia antes de guardar la anotación.
        if (q.Resultado == "Contestó" && q.TipoDocumento == "DNI" && !string.IsNullOrEmpty(q.Dni))
        {
            try
            {
                var incidencias = await ConsultarIncidenciasDni(q.Dni, ct);
                if (incidencias.Count > 0 && !(q.Observaciones ?? "").Contains(AvisoListaNegra))
                    q.Observaciones = string.IsNullOrWhiteSpace(q.Observaciones) ? AvisoListaNegra : AvisoListaNegra + "\n" + q.Observaciones;
                if ((q.Observaciones?.Length ?? 0) > 2000)
                    ModelState.AddModelError("Formulario.Observaciones", "Reduce las observaciones para incluir el aviso (máximo 2000 caracteres).");
            }
            catch (SqlException) { ModelState.AddModelError("Formulario.Dni", "No se pudo verificar el documento. Intenta nuevamente."); }
            catch (InvalidOperationException) { ModelState.AddModelError("Formulario.Dni", "No se pudo verificar el documento. Intenta nuevamente."); }
            if (!ModelState.IsValid) { var vm=Construir("hoy",null,null,null,null,null,catalogo); vm.Formulario=q; vm.AbrirModal=true; await CargarMetasVigentes(vm, ct); return View(Vista,vm); }
        }
        ReclutamientoViewModel? vmDuplicado = null;
        {
        var anterior = Datos.OrderByDescending(x => x.Id).FirstOrDefault(x => x.Celular == q.Celular);
        if (anterior != null && !(anterior.SoloObservacionListaNegra && q.Resultado == "Contestó" && anterior.Dni == q.Dni) && (!anterior.PuedeReintentar || q.Resultado != "Contestó" || (q.Interes != "No" && (q.Interes != "Sí" || (!string.IsNullOrWhiteSpace(anterior.Nombres) && !string.IsNullOrWhiteSpace(anterior.Dni) && !string.IsNullOrWhiteSpace(anterior.Apellidos) && anterior.IdPuesto.HasValue))))) { ModelState.AddModelError("Formulario.Celular", "El número ya está registrado. Consulta su seguimiento; solo los contactos pendientes admiten nuevos intentos."); vmDuplicado=Construir("hoy",null,null,null,null,null,catalogo); vmDuplicado.Formulario=q; vmDuplicado.AbrirModal=true; }
        else {
        if (anterior != null && !string.IsNullOrWhiteSpace(anterior.Procedencia)) { q.Procedencia = anterior.Procedencia; q.DetalleProcedencia = anterior.DetalleProcedencia; }
        var nuevo = new LlamadaRegistro { TipoDocumento=q.TipoDocumento, Dni=q.Dni, Nombres=q.Nombres?.Trim(), Apellidos=q.Apellidos, Celular=q.Celular, Edad=q.Edad, IdDistrito=q.IdDistrito, Distrito=q.Distrito, Procedencia=q.Procedencia, DetalleProcedencia=q.DetalleProcedencia, IdArea=q.IdArea, IdPuesto=q.IdPuesto, Area=q.Area, Puesto=q.Puesto, Experiencia=q.Experiencia, ExperienciaMesesMin=q.ExperienciaMesesMin, ExperienciaMesesMax=q.ExperienciaMesesMax, ActualmenteTrabaja=q.ActualmenteTrabaja, PretensionSalarial=q.PretensionSalarial, Disponibilidad=q.Disponibilidad, CursoSucamec=q.CursoSucamec, LicenciaL4=q.LicenciaL4, Resultado=q.Resultado, Interes=q.Interes, ProximaLlamada=q.ProximaLlamada?.Date, FechaEntrevista=q.FechaEntrevista?.Date, TipoEntrevista=q.TipoEntrevista, IdEmpresaEntrevista=q.IdEmpresaEntrevista, NombreEmpresaEntrevista=q.NombreEmpresaEntrevista, DireccionEntrevista=q.DireccionEntrevista, Observaciones=q.Observaciones };
        var errorGuardar = await GuardarGestion(nuevo, anterior?.Id ?? 0L, "R", ct);
        if (errorGuardar is ConflictObjectResult || errorGuardar is BadRequestObjectResult)
        {
            ModelState.AddModelError("", "No se pudo guardar: el contacto cambió o los datos ya no son válidos. Consulta su seguimiento.");
            vmDuplicado=Construir("hoy",null,null,null,null,null,catalogo); vmDuplicado.Formulario=q; vmDuplicado.AbrirModal=true;
        }
        else if (errorGuardar != null) return errorGuardar;
        }
        }
        if (vmDuplicado != null) { await CargarMetasVigentes(vmDuplicado, ct); return View(Vista, vmDuplicado); }
        TempData["Exito"] = "Llamada registrada correctamente.";
        return RedirectToAction(nameof(Index));
    }

}

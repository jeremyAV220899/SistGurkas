using System;
using System.Data;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SistGurkas.Models.Configuracion.Reclutamiento;
namespace SistGurkas.Controllers;

// Acceso libre temporal, igual que los mantenedores actuales de desarrollo.
[AllowAnonymous]
[Route("Configuracion/Reclutamiento/Procedencias")]
public class ProcedenciasController : Controller
{
    private readonly string conexion;
    private readonly ILogger<ProcedenciasController> logger;
    public ProcedenciasController(IConfiguration config, ILogger<ProcedenciasController> logger)
    {
        conexion = config.GetConnectionString("SistGurkas") ?? throw new InvalidOperationException("Falta la conexión SistGurkas.");
        this.logger = logger;
    }
    private async Task<ProcedenciasViewModel> Cargar()
    {
        var model = new ProcedenciasViewModel();
        using var cn = new SqlConnection(conexion);
        await cn.OpenAsync();
        using var cmd = new SqlCommand("SELECT IdProcedencia, NombreProcedencia, Activo FROM dbo.Procedencia ORDER BY IdProcedencia ASC", cn);
        using var rd = await cmd.ExecuteReaderAsync();
        while (await rd.ReadAsync()) model.Procedencias.Add(new ProcedenciaCatalogo { IdProcedencia = rd.GetInt32(0), NombreProcedencia = rd.GetString(1), Activo = rd.GetBoolean(2) });
        return model;
    }
    [HttpGet("")][HttpGet("Index")]
    public async Task<IActionResult> Index() => View("~/Views/Configuracion/Reclutamiento/Procedencias/Index.cshtml", await Cargar());
    [HttpGet("Datos")]
    public async Task<IActionResult> Datos()
    {
        try { return Json(new { ok = true, registros = (await Cargar()).Procedencias }); }
        catch (SqlException ex) { logger.LogError(ex, "Error consultando procedencias"); return StatusCode(500, new { ok = false, mensaje = "No se pudo consultar el catálogo." }); }
    }
    [HttpPost("Guardar")][ValidateAntiForgeryToken]
    public async Task<IActionResult> Guardar(int id, string? nombre)
    {
        nombre = nombre?.Trim();
        if (!ModelState.IsValid || id < 0 || string.IsNullOrWhiteSpace(nombre) || nombre.Length > 100)
            return BadRequest(new { ok = false, mensaje = "Ingrese un nombre válido de hasta 100 caracteres." });
        return await Ejecutar(@"IF EXISTS(SELECT 1 FROM dbo.Procedencia WITH (UPDLOCK,HOLDLOCK) WHERE NombreProcedencia COLLATE Latin1_General_100_CI_AI = @nombre AND IdProcedencia <> @id) THROW 51000,N'La procedencia ya existe.',1;
IF @id=0 INSERT dbo.Procedencia(NombreProcedencia,Activo) VALUES(@nombre,1);
ELSE BEGIN UPDATE dbo.Procedencia SET NombreProcedencia=@nombre WHERE IdProcedencia=@id; IF @@ROWCOUNT=0 THROW 51000,N'Procedencia no encontrada.',1; END;", id, nombre, null, id == 0 ? "Procedencia registrada correctamente." : "Procedencia actualizada correctamente.");
    }
    [HttpPost("Estado")][ValidateAntiForgeryToken]
    public async Task<IActionResult> Estado(int id, bool? valor)
    {
        if (!ModelState.IsValid || id <= 0 || !valor.HasValue) return BadRequest(new { ok = false, mensaje = "Solicitud inválida." });
        return await Ejecutar("UPDATE dbo.Procedencia SET Activo=@valor WHERE IdProcedencia=@id; IF @@ROWCOUNT=0 THROW 51000,N'Procedencia no encontrada.',1;", id, null, valor, valor.Value ? "Procedencia habilitada correctamente." : "Procedencia deshabilitada correctamente.");
    }
    private async Task<IActionResult> Ejecutar(string sql, int id, string? nombre, bool? valor, string mensaje)
    {
        try
        {
            using var cn = new SqlConnection(conexion);
            await cn.OpenAsync();
            using var tx = cn.BeginTransaction(IsolationLevel.Serializable);
            using var cmd = new SqlCommand(sql, cn, tx);
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
            cmd.Parameters.Add("@nombre", SqlDbType.NVarChar, 100).Value = (object?)nombre ?? DBNull.Value;
            cmd.Parameters.Add("@valor", SqlDbType.Bit).Value = (object?)valor ?? DBNull.Value;
            await cmd.ExecuteNonQueryAsync();
            tx.Commit();
            return Json(new { ok = true, mensaje });
        }
        catch (SqlException ex) when (ex.Number == 51000 || ex.Number == 2601 || ex.Number == 2627)
        { return Conflict(new { ok = false, mensaje = ex.Number == 51000 ? ex.Message : "La procedencia ya existe." }); }
        catch (SqlException ex) { logger.LogError(ex, "Error guardando procedencia"); return StatusCode(500, new { ok = false, mensaje = "No se pudo guardar el cambio." }); }
    }
}

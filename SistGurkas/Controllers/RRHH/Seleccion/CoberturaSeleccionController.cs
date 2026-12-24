using System;
using System.Data;
using System.Security.Claims;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SistGurkas.Models.RRHH.Seleccion;
using SistGurkas.Models.Operaciones.RequerimientoPersonal;
using SistGurkas.Services.Seguridad;
namespace SistGurkas.Controllers;
[Authorize]
[Route("RRHH/Seleccion/Cobertura")]
[ResponseCache(NoStore=true, Location=ResponseCacheLocation.None)]
public sealed class CoberturaSeleccionController : Controller
{
    private readonly IConfiguration config;
    private readonly ILogger<CoberturaSeleccionController> logger;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public CoberturaSeleccionController(IConfiguration config, ILogger<CoberturaSeleccionController> logger)
    { this.config=config; this.logger=logger; }
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct, string? buscar=null, string? cobertura=null, int pagina=1, bool comparar=false)
    {
        var acceso=await PermisosService.LeerAccesoAsync(HttpContext,config,logger);
        if(acceso.ErrorConsulta) return StatusCode(503);
        if(!acceso.Tiene("RRHH.SELECCION.REQUERIMIENTOS.VER")) return StatusCode(403);
        if(comparar && !acceso.Tiene(PermisosService.PostulantesSeleccion)) return StatusCode(403);
        var usuario=User.Identity?.Name;
        if(string.IsNullOrWhiteSpace(usuario) || usuario.Length>80 || !int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id) || id<=0) return StatusCode(403);
        buscar=buscar?.Trim() ?? ""; cobertura=cobertura?.Trim() ?? "";
        if(!ModelState.IsValid || buscar.Length>150 || pagina<1 || (cobertura!="" && cobertura!="Pendientes" && cobertura!="Completados")) return BadRequest("Filtros inválidos.");
        // Comparación: consulta del mismo SP, exclusivamente vacantes por completar.
        if(comparar) cobertura="Pendientes";
        var vm=new CoberturaSeleccionViewModel { Buscar=buscar,Cobertura=cobertura };
        try
        {
            using var cn=new SqlConnection(config.GetConnectionString("SistGurkas") ?? throw new InvalidOperationException("Falta conexión SistGurkas."));
            await cn.OpenAsync(ct);
            using var cmd=cn.CreateCommand(); cmd.CommandType=CommandType.StoredProcedure; cmd.CommandText="dbo.SP_SELECCION_REQUERIMIENTOS_COBERTURA";
            cmd.Parameters.Add("@IdActor",SqlDbType.Int).Value=id;
            cmd.Parameters.Add("@Usuario",SqlDbType.NVarChar,80).Value=usuario;
            cmd.Parameters.Add("@Buscar",SqlDbType.NVarChar,150).Value=buscar.Length==0 ? (object)DBNull.Value : buscar;
            cmd.Parameters.Add("@Cobertura",SqlDbType.VarChar,15).Value=cobertura.Length==0 ? (object)DBNull.Value : cobertura;
            cmd.Parameters.Add("@Pagina",SqlDbType.Int).Value=pagina;
            using var r=await cmd.ExecuteReaderAsync(ct);
            if(!await r.ReadAsync(ct)) throw new InvalidOperationException("Falta resumen.");
            vm.Total=r.GetInt64(0); vm.Completados=r.GetInt64(1); vm.Solicitados=r.GetInt64(2); vm.Cubiertos=r.GetInt64(3); vm.Pagina=r.GetInt32(4);
            if(!await r.NextResultAsync(ct)) throw new InvalidOperationException("Faltan filas.");
            while(await r.ReadAsync(ct))
            {
                var ficha=JsonSerializer.Deserialize<RequerimientoRegistro>(r.GetString(7),Json) ?? throw new InvalidOperationException("Ficha inválida.");
                if(ficha.Datos==null || ficha.SedeRegistrada==null || ficha.Datos.Detalles==null || ficha.PuestosRegistrados==null) throw new InvalidOperationException("Ficha incompleta.");
                vm.Filas.Add(new CoberturaSeleccionFila { Id=r.GetInt64(0),Codigo=r.GetString(1),FechaEnvio=r.GetDateTime(2),FechaRequerida=r.GetDateTime(3),Prioridad=r.GetString(4),Solicitados=r.GetInt64(5),Cubiertos=r.GetInt64(6),Ficha=ficha });
            }
            if(comparar) return PartialView("~/Views/RRHH/Seleccion/Postulantes/_RequerimientosComparacion.cshtml",vm);
            return View("~/Views/RRHH/Seleccion/CoberturaSeleccion/Index.cshtml",vm);
        }
        catch(SqlException ex) when(ex.Number==51931) { return StatusCode(403); }
        catch(Exception ex) when(ex is not OperationCanceledException)
        { logger.LogError("Error consultando cobertura de Selección. Tipo: {Tipo}; SQL: {Numero}",ex.GetType().Name,(ex as SqlException)?.Number); return StatusCode(503,"No se pudo consultar la cobertura. Verifique la instalación SQL y los registros de Operaciones."); }
    }
}

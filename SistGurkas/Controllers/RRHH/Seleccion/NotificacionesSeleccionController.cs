using System;
using System.Data;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace SistGurkas.Controllers;
[Authorize]
[Route("NotificacionesSeleccion")]
[ResponseCache(NoStore=true, Location=ResponseCacheLocation.None)]
public class NotificacionesSeleccionController : Controller
{
    private readonly IConfiguration config;
    private readonly ILogger<NotificacionesSeleccionController> logger;
    public NotificacionesSeleccionController(IConfiguration config, ILogger<NotificacionesSeleccionController> logger) { this.config=config; this.logger=logger; }
    private int? Usuario(SqlConnection cn)
    {
        var nombre=User.Identity?.Name;
        if(string.IsNullOrWhiteSpace(nombre)) return null;
        using var cmd=cn.CreateCommand();
        cmd.CommandText="SELECT TOP (2) IdUsuario FROM dbo.T_USUARIO WHERE Usuario=@nombre AND Estado=1 AND Bloqueado=0";
        cmd.Parameters.Add("@nombre",SqlDbType.NVarChar,80).Value=nombre;
        using var r=cmd.ExecuteReader(); if(!r.Read()) return null; var id=r.GetInt32(0); if(r.Read()) return null; r.Close();
        // Acceso temporal a avisos durante desarrollo; no concede permisos de cobertura.
        return id;
    }
    private SqlConnection Conexion() { return new SqlConnection(config.GetConnectionString("SistGurkas")); }
    private static SqlCommand SP(SqlConnection cn,string nombre,int id) { var cmd=cn.CreateCommand(); cmd.CommandType=CommandType.StoredProcedure; cmd.CommandText=nombre; cmd.Parameters.Add("@IdUsuario",SqlDbType.Int).Value=id; return cmd; }
    [HttpGet("Estado")]
    public IActionResult Estado()
    {
        try { using var cn=Conexion();cn.Open();var id=Usuario(cn);if(id==null)return Json(new { autorizado=false });using var cmd=SP(cn,"dbo.SP_Notificaciones_Contador",id.Value);return Json(new { autorizado=true,sinLeer=Convert.ToInt64(cmd.ExecuteScalar()) }); }
        catch(Exception ex){logger.LogError(ex,"Error consultando notificaciones");return StatusCode(503);}
    }
    [HttpGet("Listar")]
    public IActionResult Listar(int pagina=1)
    {
        if(pagina<1)return BadRequest();
        try { using var cn=Conexion();cn.Open();var id=Usuario(cn);if(id==null)return Forbid();using var cmd=SP(cn,"dbo.SP_Notificaciones_Listar",id.Value);cmd.Parameters.Add("@Pagina",SqlDbType.Int).Value=pagina;cmd.Parameters.Add("@Tam",SqlDbType.Int).Value=20;using var r=cmd.ExecuteReader();var filas=new List<object>();while(r.Read())filas.Add(new {id=r.GetInt64(0).ToString(System.Globalization.CultureInfo.InvariantCulture),tipo=r.GetString(1),fecha=r.GetDateTime(2).ToString("dd/MM/yyyy HH:mm:ss"),leida=!r.IsDBNull(3),codigo=r.GetString(4),estado=r.GetString(5),prioridad=r.GetString(6),cantidad=r.GetInt32(7)});return new JsonResult(new {filas}, new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase }); }
        catch(Exception ex){logger.LogError(ex,"Error consultando notificaciones");return StatusCode(503);}
    }
    [HttpPost("Leer")][ValidateAntiForgeryToken]
    public IActionResult Leer(long id)
    {
        if(id<=0)return BadRequest();
        try {using var cn=Conexion();cn.Open();var usuario=Usuario(cn);if(usuario==null)return Forbid();using var cmd=SP(cn,"dbo.SP_Notificaciones_MarcarLeida",usuario.Value);cmd.Parameters.Add("@IdNotificacion",SqlDbType.BigInt).Value=id;cmd.ExecuteNonQuery();return Json(new {ok=true});}
        catch(Exception ex){logger.LogError(ex,"Error marcando notificación");return StatusCode(503);}
    }
}

using System;
using System.Data;
using System.Text.Json.Nodes;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using SistGurkas.Models.Operaciones.RequerimientoPersonal;

namespace SistGurkas.Controllers;

[Authorize]
[Route("Operaciones/RequerimientoPersonal")]
public class RequerimientoPersonalController : Controller
{
    private readonly IConfiguration _config;
    private readonly ILogger<RequerimientoPersonalController> _logger;
    public RequerimientoPersonalController(IConfiguration config, ILogger<RequerimientoPersonalController> logger) { _config = config; _logger = logger; }
    private static DateTime Ahora => DateTime.UtcNow.AddHours(-5);
    private string Usuario => User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.Identity?.Name ?? "";
    private string Nombre => User.Identity?.Name ?? Usuario;
    private static string Texto(SqlDataReader r, int i) => r.IsDBNull(i) ? "" : (Convert.ToString(r.GetValue(i), CultureInfo.InvariantCulture) ?? "").Trim();
    private static double? Coordenada(SqlDataReader r, int i, double limite)
    {
        var texto=Texto(r,i);
        // Si SQL almacena coordenadas como texto, admitir coma decimal sin separadores de miles.
        if (texto.Contains(',') && !texto.Contains('.') && texto.Count(x=>x==',')==1) texto=texto.Replace(',','.');
        if (!double.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) return null;
        return double.IsNaN(n) || double.IsInfinity(n) || Math.Abs(n)>limite ? null : n;
    }
    private RequerimientoPersonalViewModel CargarCatalogos()
    {
        var vm = new RequerimientoPersonalViewModel { Usuario=Nombre, Hoy=Ahora.Date, MapsKey=_config["GoogleMaps:EmbedApiKey"] ?? "" };
        using var cn = new SqlConnection(_config.GetConnectionString("SistGurkas"));
        cn.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = @"SELECT IdEmpresa, NombreEmpresa FROM dbo.Empresa WHERE IdEstado=1 ORDER BY NombreEmpresa;
SELECT u.IdUnidad,u.IdEmpresa,u.NombreComercial,u.RazonSocial FROM dbo.T_Unidad u INNER JOIN dbo.Empresa e ON e.IdEmpresa=u.IdEmpresa WHERE u.IdEstado=1 AND e.IdEstado=1 ORDER BY u.NombreComercial,u.RazonSocial;
SELECT s.IdSede,e.IdEmpresa,e.NombreEmpresa,u.IdUnidad,u.NombreComercial,u.RazonSocial,s.NombreSede,s.Direccion,s.Latitud,s.Longitud FROM dbo.t_sede s INNER JOIN dbo.T_Unidad u ON u.CodigoUnidad=s.CodigoUnidad INNER JOIN dbo.Empresa e ON e.IdEmpresa=u.IdEmpresa WHERE s.IdEstado=1 AND u.IdEstado=1 AND e.IdEstado=1 ORDER BY s.NombreSede;
SELECT p.IdPuesto,a.NombreArea,p.NombrePuesto FROM dbo.Puesto p INNER JOIN dbo.Area a ON a.IdArea=p.IdArea WHERE p.Activo=1 AND a.Activo=1 AND UPPER(LTRIM(RTRIM(a.NombreArea))) IN (N'CENTRO DE CONTROL', N'OPERACIONES') ORDER BY a.NombreArea,p.NombrePuesto;";
        using var r=cmd.ExecuteReader();
        while(r.Read()) vm.Empresas.Add(new(r.GetInt32(0),Texto(r,1)));
        r.NextResult();
        while(r.Read()) vm.Unidades.Add(new(Texto(r,0),r.GetInt32(1),Texto(r,2),Texto(r,3)));
        r.NextResult();
        while(r.Read()) vm.Sedes.Add(new(Texto(r,0),r.GetInt32(1),Texto(r,2),Texto(r,3),string.IsNullOrWhiteSpace(Texto(r,4))?Texto(r,5):Texto(r,4),Texto(r,6),Texto(r,7),Coordenada(r,8,90),Coordenada(r,9,180)));
        r.NextResult();
        while(r.Read()) vm.Puestos.Add(new(r.GetInt32(0),Texto(r,1),Texto(r,2)));
        return vm;
    }
    private static readonly string[] Motivos = {"Nueva unidad","Incremento de personal","Reemplazo","Vacaciones","Cobertura temporal","Otros"};
    private static readonly string[] Prioridades = {"Normal","Alta","Urgente"};
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static string Foto(RequerimientoRegistro r) => JsonSerializer.Serialize(new { r.Estado, r.Datos, r.SedeRegistrada, r.PuestosRegistrados }, Json);
    private IActionResult Error(string m, int code=400) => StatusCode(code,new { ok=false, mensaje=m });
    [HttpGet("")][HttpGet("Index")]
    public IActionResult Index()
    {
        if(ResolverUsuario()==null) return Forbid();
        RequerimientoPersonalViewModel vm;
        try { vm=CargarCatalogos(); }
        catch(Exception ex) { _logger.LogError(ex,"Error consultando catálogos de requerimientos"); vm=new() { Usuario=Nombre, Hoy=Ahora.Date, ErrorCatalogos="No se pudieron cargar los catálogos. Verifica la conexión y vuelve a ingresar." }; }
        return View("~/Views/Operaciones/RequerimientoPersonal/Index.cshtml",vm);
    }
    private SqlConnection Conexion() { var cn=new SqlConnection(_config.GetConnectionString("SistGurkas")); cn.Open(); return cn; }
    private int? ResolverUsuario()
    {
        var nombre=User.Identity?.Name;
        if(string.IsNullOrWhiteSpace(nombre)) return null;
        using var cn=Conexion(); using var cmd=cn.CreateCommand();
        cmd.CommandText="SELECT TOP (2) IdUsuario FROM dbo.T_USUARIO WHERE Usuario=@nombre AND Estado=1 AND Bloqueado=0";
        cmd.Parameters.Add("@nombre",SqlDbType.NVarChar,80).Value=nombre;
        using var r=cmd.ExecuteReader(); if(!r.Read()) return null; var id=r.GetInt32(0); return r.Read()?null:id;
    }
    private static SqlCommand SP(SqlConnection cn,string nombre, int usuario, params (string,object?)[] args)
    {
        var cmd=cn.CreateCommand(); cmd.CommandText=nombre; cmd.CommandType=CommandType.StoredProcedure;
        cmd.Parameters.Add("@IdUsuario",SqlDbType.Int).Value=usuario;
        foreach(var arg in args) cmd.Parameters.AddWithValue(arg.Item1,arg.Item2??DBNull.Value);
        return cmd;
    }
    private IActionResult Fallo(Exception ex) { if(ex is SqlException sql && sql.Number==51000) return Error(sql.Message,409); _logger.LogError(ex,"Error SQL requerimientos"); return Error("No se pudo completar la operación.",503); }
    [HttpGet("Datos")][ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public IActionResult Datos(int pagina=1,int tam=10,string? buscar=null,string? estado=null,string? prioridad=null)
    {
        buscar ??= string.Empty;
        estado ??= string.Empty;
        prioridad ??= string.Empty;
        try { var usuario=ResolverUsuario(); if(usuario==null) return Error("Sesión no identificada.",401);
        if(pagina<1 || !new[]{10,25,50,100}.Contains(tam) || buscar.Length>250 || estado.Length>30 || prioridad.Length>20) return Error("Filtros inválidos.");
        using var cn=Conexion(); using var cmd=SP(cn,"dbo.SP_RequerimientosOperaciones_Listar",usuario.Value,("@Pagina",pagina),("@Tam",tam),("@Buscar",buscar),("@Estado",estado),("@Prioridad",prioridad)); using var r=cmd.ExecuteReader();
        r.Read(); var total=r.GetInt64(0); var activos=r.GetInt64(1); var solicitados=r.GetInt64(2); var cubiertos=r.GetInt64(3); r.NextResult(); var filas=new List<object>();
        while(r.Read()) { var f=JsonNode.Parse(r.GetString(4))!; filas.Add(new {id=r.GetInt64(0),version=r.GetInt32(1),codigo=r.GetString(2),fechaSolicitud=r.GetDateTime(3),estado=f["estado"],datos=f["datos"],sedeRegistrada=f["sedeRegistrada"],puestosRegistrados=f["puestosRegistrados"],puedeCancelar=r.GetBoolean(5),fechaEnvio=r.IsDBNull(6)?(DateTime?)null:r.GetDateTime(6),cubiertos=r.GetInt64(7),puedeEditar=r.GetBoolean(8)}); }
        return Content(JsonSerializer.Serialize(new {total,activos,solicitados,cubiertos,filas},Json),"application/json"); } catch(Exception ex){return Fallo(ex);}
    }
    [HttpGet("Bitacora")][ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public IActionResult Bitacora(long id,int pagina=1,int tam=10,long? corte=null)
    {
        try { var usuario=ResolverUsuario(); if(usuario==null) return Error("Sesión no identificada.",401);
        using var cn=Conexion(); using var cmd=SP(cn,"dbo.SP_RequerimientosOperaciones_Bitacora",usuario.Value,("@Id",id),("@Pagina",pagina),("@Tam",tam),("@Corte",corte)); using var r=cmd.ExecuteReader(); r.Read();var total=r.GetInt64(0);var limite=r.GetInt64(1);r.NextResult();var filas=new List<RequerimientoMovimiento>();
        while(r.Read()) filas.Add(new(r.GetDateTime(0),r.GetString(1),r.GetString(2),r.GetString(3),r.IsDBNull(4)?null:r.GetString(4),r.GetString(5)));
        return Content(JsonSerializer.Serialize(new {total,corte=limite,filas},Json),"application/json"); } catch(Exception ex){return Fallo(ex);}
    }
    [HttpPost("Guardar")][ValidateAntiForgeryToken]
    public IActionResult Guardar([FromBody] RequerimientoRequest? p)
    {
        if(string.IsNullOrWhiteSpace(Usuario)) return Error("Sesión no identificada.",401);
        if(p==null || !ModelState.IsValid) return Error("Revisa los campos obligatorios y sus límites.");
        RequerimientoPersonalViewModel catalogos;
        try { catalogos=CargarCatalogos(); }
        catch(Exception ex) { _logger.LogError(ex,"Error validando catálogos de requerimientos"); return Error("No se pudieron validar los catálogos. Intenta nuevamente.",503); }
        var sedeSeleccionada=catalogos.Sedes.Where(s=>s.Id==p.SedeId && s.UnidadId==p.UnidadId && s.EmpresaId==p.EmpresaId).ToList();
        if(sedeSeleccionada.Count!=1 || !Motivos.Contains(p.Motivo) || !Prioridades.Contains(p.Prioridad)) return Error("Selecciona valores válidos del catálogo.");
        if(p.FechaRequerida==default || p.FechaRequerida.Date<Ahora.Date) return Error("La fecha requerida no puede ser anterior a hoy.");
        if(p.Detalles==null || p.Detalles.Count==0 || p.Detalles.Count>30 || p.Detalles.Any(d=>d==null || !catalogos.Puestos.Any(x=>x.Id==d.PuestoId) || !new[]{"No requerido","Vigente obligatorio","Puede regularizarse"}.Contains(d.Sucamec) || !new[]{"No requerida","Obligatoria","Deseable"}.Contains(d.Licencia) || !new[]{"No especificado","Secundaria completa","Técnico","Superior"}.Contains(d.Instruccion) || !new[]{"Diurno","Nocturno","Rotativo"}.Contains(d.Turno) || !new[]{"6x1","5x2","14x7","Otros"}.Contains(d.Regimen))) return Error("Revisa los puestos y requisitos.");
        try {
            var usuario=ResolverUsuario(); if(usuario==null) return Error("Sesión no identificada.",401);
            var ficha=Foto(new RequerimientoRegistro {Datos=p,SedeRegistrada=sedeSeleccionada[0],PuestosRegistrados=catalogos.Puestos.Where(x=>p.Detalles.Any(d=>d.PuestoId==x.Id)).ToList()});
            using var cn=Conexion(); using var cmd=SP(cn,"dbo.SP_RequerimientosOperaciones_Guardar",usuario.Value,("@Id",p.Id),("@Version",p.Version),("@Ficha",ficha),("@Enviar",p.Enviar),("@MotivoCambio",p.MotivoCambio)); cmd.ExecuteNonQuery();
            return Json(new {ok=true,mensaje="Requerimiento guardado correctamente."});
        } catch(Exception ex){return Fallo(ex);}
    }
    [HttpPost("Cancelar")][ValidateAntiForgeryToken]
    public IActionResult Cancelar([FromBody] RequerimientoAccion? p)
    {
        if(p==null || !ModelState.IsValid || string.IsNullOrWhiteSpace(p.Motivo)) return Error("Indica el motivo de cancelación.");
        try {var usuario=ResolverUsuario();if(usuario==null)return Error("Sesión no identificada.",401);
        using var cn=Conexion();using var cmd=SP(cn,"dbo.SP_RequerimientosOperaciones_Cancelar",usuario.Value,("@Id",p.Id),("@Version",p.Version),("@Motivo",p.Motivo));cmd.ExecuteNonQuery();return Json(new {ok=true,mensaje="Requerimiento cancelado correctamente."});}catch(Exception ex){return Fallo(ex);}
    }
}

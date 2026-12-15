using System;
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
    private static readonly object Sync = new();
    private static readonly List<RequerimientoRegistro> Registros = new();
    private static int Secuencia;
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
SELECT u.CodigoUnidad,u.IdEmpresa,u.NombreComercial,u.RazonSocial FROM dbo.T_Unidad u INNER JOIN dbo.Empresa e ON e.IdEmpresa=u.IdEmpresa WHERE u.IdEstado=1 AND e.IdEstado=1 ORDER BY u.NombreComercial,u.RazonSocial;
SELECT s.CodigoSede,e.IdEmpresa,e.NombreEmpresa,u.CodigoUnidad,u.NombreComercial,u.RazonSocial,s.NombreSede,s.Direccion,s.Latitud,s.Longitud FROM dbo.t_sede s INNER JOIN dbo.T_Unidad u ON u.CodigoUnidad=s.CodigoUnidad INNER JOIN dbo.Empresa e ON e.IdEmpresa=u.IdEmpresa WHERE s.IdEstado=1 AND u.IdEstado=1 AND e.IdEstado=1 ORDER BY s.NombreSede;
SELECT p.IdPuesto,a.NombreArea,p.NombrePuesto FROM dbo.Puesto p INNER JOIN dbo.Area a ON a.IdArea=p.IdArea WHERE p.Activo=1 AND a.Activo=1 ORDER BY a.NombreArea,p.NombrePuesto;";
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
        if(string.IsNullOrWhiteSpace(Usuario)) return Forbid();
        RequerimientoPersonalViewModel vm;
        try { vm=CargarCatalogos(); }
        catch(Exception ex) { _logger.LogError(ex,"Error consultando catálogos de requerimientos"); vm=new() { Usuario=Nombre, Hoy=Ahora.Date, ErrorCatalogos="No se pudieron cargar los catálogos. Verifica la conexión y vuelve a ingresar." }; }
        return View("~/Views/Operaciones/RequerimientoPersonal/Index.cshtml",vm);
    }
    [HttpGet("Datos")]
    [ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public IActionResult Datos()
    {
        if(string.IsNullOrWhiteSpace(Usuario)) return Error("Sesión no identificada.",401);
        lock(Sync) return Content(JsonSerializer.Serialize(Registros.Where(r=>r.Usuario==Usuario).OrderByDescending(r=>r.Id).ToList(),Json),"application/json");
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
        lock(Sync)
        {
            var nuevo=p.Id==0;
            var r=nuevo?new RequerimientoRegistro { Id=++Secuencia, Usuario=Usuario, FechaSolicitud=Ahora }:Registros.FirstOrDefault(x=>x.Id==p.Id && x.Usuario==Usuario);
            if(r==null) return Error("Requerimiento no encontrado.",404);
            if(!nuevo && (r.Version!=p.Version || r.Estado=="Cancelado")) return Error("El registro cambió o fue cancelado. Actualiza el listado.",409);
            if(!nuevo && string.IsNullOrWhiteSpace(p.MotivoCambio)) return Error("Indica el motivo de la modificación.");
            var antes=nuevo?null:Foto(r);
            var estado=r.Estado;
            p.Id=r.Id; p.Version=++r.Version; p.FechaRequerida=p.FechaRequerida.Date;
            r.Datos=p;
            r.SedeRegistrada=sedeSeleccionada[0];
            r.PuestosRegistrados=catalogos.Puestos.Where(x=>p.Detalles.Any(d=>d.PuestoId==x.Id)).ToList();
            if(p.Enviar && r.Estado=="Borrador") r.Estado="Pendiente";
            r.Bitacora.Add(new(Ahora,Nombre,nuevo?"Creación":estado!=r.Estado?"Edición y envío":"Edición",nuevo?"Asignación inicial":p.MotivoCambio!,antes,Foto(r)));
            if(nuevo) Registros.Add(r);
            return Json(new {ok=true,mensaje=nuevo?"Requerimiento registrado correctamente.":"Requerimiento actualizado correctamente."});
        }
    }
    [HttpPost("Cancelar")][ValidateAntiForgeryToken]
    public IActionResult Cancelar([FromBody] RequerimientoAccion? p)
    {
        if(string.IsNullOrWhiteSpace(Usuario)) return Error("Sesión no identificada.",401);
        if(p==null || !ModelState.IsValid || string.IsNullOrWhiteSpace(p.Motivo)) return Error("Indica el motivo de cancelación.");
        lock(Sync)
        {
            var r=Registros.FirstOrDefault(x=>x.Id==p.Id && x.Usuario==Usuario);
            if(r==null) return Error("Requerimiento no encontrado.",404);
            if(r.Estado=="Cancelado" || r.Version!=p.Version) return Error("El registro cambió o ya está cancelado.",409);
            var antes=Foto(r); r.Estado="Cancelado"; r.Datos.Version=++r.Version;
            r.Bitacora.Add(new(Ahora,Nombre,"Cancelación",p.Motivo,antes,Foto(r)));
            return Json(new {ok=true,mensaje="Requerimiento cancelado correctamente."});
        }
    }
}

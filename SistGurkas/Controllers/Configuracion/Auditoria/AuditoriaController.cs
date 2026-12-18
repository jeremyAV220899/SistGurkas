using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SistGurkas.Models.Configuracion;

namespace SistGurkas.Controllers;
[Route("Configuracion/Auditoria")]
public sealed class AuditoriaController : SeguridadBaseController
{
    public AuditoriaController(IConfiguration c, ILogger<AuditoriaController> l) : base(c,l) { }

    [HttpGet("")][HttpGet("Index")]
    public IActionResult Index(string filtro="", string estado="", int pagina=1, int tamano=10,
        string usuario="", string responsable="", string ip="", string desde="", string hasta="")
    {
        if (!new[]{10,25,50,100}.Contains(tamano)) tamano=10;
        var m=new SeguridadViewModel {
            Seccion="Auditoria", Filtro=Cortar(filtro,80), Pagina=Math.Max(1,pagina), Tamano=tamano,
            AuditoriaUsuario=Cortar(usuario,80), AuditoriaResponsable=Cortar(responsable,80),
            AuditoriaIP=Cortar(ip,45), AuditoriaDesde=Cortar(desde,10), AuditoriaHasta=Cortar(hasta,10)
        };
        const string vista="~/Views/Configuracion/Auditoria/Index.cshtml";
        try {
            using var c=Abrir();
            var a=Identidad(c);
            if(a==null || !a.Permisos.Contains("ERP.AUDITORIA.VER")) return Forbid();
            m.ActorId=a.Id; m.Permisos=a.Permisos; m.Escritura=false;
            if(!ModelState.IsValid || !FechaFiltro(desde,out var inicio) || !FechaFiltro(hasta,out var fin) ||
                (fin.HasValue && fin.Value.Date==DateTime.MaxValue.Date) ||
                (inicio.HasValue && fin.HasValue && inicio.Value>fin.Value)) {
                m.AuditoriaAviso="Rango o parámetros inválidos. Revise los filtros."; m.Pagina=1;
                return View(vista,m);
            }
            if(m.AuditoriaIP.Length>0 && !IPAddress.TryParse(m.AuditoriaIP,out _)) {
                m.AuditoriaAviso="Ingrese una dirección IP válida (IPv4 o IPv6)."; m.Pagina=1;
                return View(vista,m);
            }
            // Resolver por nombre de cuenta, nunca por IDs enviados por el navegador.
            int? idUsuario=ResolverUsuario(c,m.AuditoriaUsuario);
            int? idResponsable=ResolverUsuario(c,m.AuditoriaResponsable);
            if((m.AuditoriaUsuario.Length>0 && !idUsuario.HasValue) ||
                (m.AuditoriaResponsable.Length>0 && !idResponsable.HasValue)) {
                m.Pagina=1; return View(vista,m);
            }
            CargarPagina(c,m,a.Id,idUsuario,idResponsable,inicio,fin?.AddDays(1));
            var paginas=Math.Max(1L, m.AuditoriaTotal/m.Tamano+(m.AuditoriaTotal%m.Tamano==0?0:1));
            if(m.Pagina>paginas) {
                m.Pagina=(int)paginas;
                CargarPagina(c,m,a.Id,idUsuario,idResponsable,inicio,fin?.AddDays(1));
            }
            return View(vista,m);
        } catch(SqlException ex) when(ex.Number==51104) { return Forbid(); }
        catch(SqlException ex) when(ex.Number==2812) {
            Log.LogError(ex,"Falta el procedimiento de auditoría V11 en la conexión de la aplicación");
            return StatusCode(503,"No está disponible SP_USUARIO_AUDITORIA_PAGINAR_V11 en la base conectada. Verifique la instalación SQL V11.");
        } catch(Exception ex) {
            Log.LogError(ex,"Error consultando auditoría V11");
            return StatusCode(500,"No se pudo consultar auditoría. Revise el registro del servidor y el permiso EXECUTE del SP V11.");
        }
    }
    private static bool FechaFiltro(string? valor,out DateTime? fecha) {
        fecha=null;
        if(string.IsNullOrWhiteSpace(valor)) return true;
        if(!DateTime.TryParseExact(valor,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var dt)) return false;
        fecha=dt.Date; return true;
    }
    private static int? ResolverUsuario(SqlConnection c,string usuario) {
        if(string.IsNullOrWhiteSpace(usuario)) return null;
        using var cmd=Cmd(c,null,"SELECT IdUsuario FROM dbo.T_USUARIO WHERE Usuario=@Usuario",false,S("@Usuario",usuario,80));
        var valor=cmd.ExecuteScalar(); return valor is int id?id:(int?)null;
    }
    private static void CargarPagina(SqlConnection c,SeguridadViewModel m,int actor,int? usuario,int? responsable,DateTime? desde,DateTime? hasta) {
        using var cmd=Cmd(c,null,"dbo.SP_USUARIO_AUDITORIA_PAGINAR_V11",true,
            I("@ActorUsuarioId",actor),I("@Pagina",m.Pagina),I("@Tamano",m.Tamano),I("@IdUsuario",usuario),
            I("@ResponsableId",responsable),S("@Evento",m.Filtro,80),S("@IP",m.AuditoriaIP,45),
            P("@Desde",SqlDbType.DateTime2,desde),P("@HastaExclusivo",SqlDbType.DateTime2,hasta));
        using var r=cmd.ExecuteReader();
        if(!r.Read()) throw new InvalidOperationException("El SP no devolvió el total de auditoría.");
        m.AuditoriaTotal=Convert.ToInt64(r["Total"],CultureInfo.InvariantCulture);
        m.Total=(int)Math.Min(int.MaxValue,m.AuditoriaTotal);
        if(!r.NextResult()) throw new InvalidOperationException("El SP no devolvió la página de auditoría.");
        m.Filas.Clear();
        while(r.Read()) {
            var fila=new Dictionary<string,object?>(StringComparer.OrdinalIgnoreCase);
            for(int i=0;i<r.FieldCount;i++) fila[r.GetName(i)]=r.IsDBNull(i)?null:r.GetValue(i);
            m.Filas.Add(fila);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SistGurkas.Models.Configuracion;
namespace SistGurkas.Controllers;
[Authorize]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore=true, Location=ResponseCacheLocation.None)]
public abstract class SeguridadBaseController : Controller
{
    protected readonly IConfiguration Config;
    protected readonly ILogger Log;
    protected SeguridadBaseController(IConfiguration config, ILogger log) { Config=config; Log=log; }
    protected SqlConnection Abrir() { var c=new SqlConnection(Config.GetConnectionString("SistGurkas")); try { c.Open(); return c; } catch { c.Dispose(); throw; } }
    protected static SqlParameter P(string n,SqlDbType t,object? v,int size=0) { var p=new SqlParameter(n,t); if(size!=0)p.Size=size; p.Value=v??DBNull.Value; return p; }
    protected static SqlParameter I(string n,int? v)=>P(n,SqlDbType.Int,v);
    protected static SqlParameter S(string n,string? v,int len)=>P(n,SqlDbType.NVarChar,string.IsNullOrWhiteSpace(v)?null:v.Trim(),len);
    protected static SqlParameter B(string n,bool? v)=>P(n,SqlDbType.Bit,v);
    // V11: contexto de IP aislado por objeto de conexión, solamente durante Escribir.
    // Mantiene la firma estática de Cmd/Run y todos los parámetros originales.
    private sealed class ContextoIp { public string Ip { get; } public ContextoIp(string ip) { Ip=ip; } }
    private static readonly ConditionalWeakTable<SqlConnection,ContextoIp> ContextosIp=new();
    private static readonly HashSet<string> SpConIp=new(StringComparer.OrdinalIgnoreCase) {
        "dbo.SP_PERMISO_CREAR","dbo.SP_ROL_PERMISOS_REEMPLAZAR","dbo.SP_USUARIO_ROLES_REEMPLAZAR",
        "dbo.SP_USUARIO_DESBLOQUEAR","dbo.SP_USUARIO_EDITAR","dbo.SP_USUARIO_ESTADO","dbo.SP_USUARIO_PASSWORD_HASH_ACTUALIZAR"
    };
    protected static SqlCommand Cmd(SqlConnection c,SqlTransaction? tx,string name,bool sp,params SqlParameter[] ps) {
        var cmd=c.CreateCommand();
        try {
            cmd.Transaction=tx;cmd.CommandText=name;cmd.CommandType=sp?CommandType.StoredProcedure:CommandType.Text;cmd.Parameters.AddRange(ps);
            var nombre= name.StartsWith("dbo.",StringComparison.OrdinalIgnoreCase)?name:"dbo."+name;
            if(sp&&tx!=null&&SpConIp.Contains(nombre)&&ContextosIp.TryGetValue(c,out var contexto)&&!cmd.Parameters.Contains("@IP")) {
                // Compatibilidad V10: solo agregar el argumento si el SP vigente lo acepta.
                using var comprobar=c.CreateCommand();comprobar.Transaction=tx;
                comprobar.CommandText="SELECT COUNT(*) FROM sys.parameters WHERE object_id=OBJECT_ID(@SP,N'P') AND name=N'@IP'";
                comprobar.Parameters.Add(S("@SP",nombre,128));
                if(Convert.ToInt32(comprobar.ExecuteScalar())>0)cmd.Parameters.Add(S("@IP",contexto.Ip,45));
            }
            return cmd;
        } catch { cmd.Dispose();throw; }
    }
    protected static List<Dictionary<string,object?>> Rows(SqlConnection c,SqlTransaction? tx,string name,bool sp,params SqlParameter[] ps) { using var cmd=Cmd(c,tx,name,sp,ps);using var r=cmd.ExecuteReader();var rows=new List<Dictionary<string,object?>>();while(r.Read()){var d=new Dictionary<string,object?>(StringComparer.OrdinalIgnoreCase);for(int i=0;i<r.FieldCount;i++)d[r.GetName(i)]=r.IsDBNull(i)?null:r.GetValue(i);rows.Add(d);}return rows; }
    protected static void Run(SqlConnection c,SqlTransaction tx,string sp,params SqlParameter[] ps){using var cmd=Cmd(c,tx,sp,true,ps);cmd.ExecuteNonQuery();}
    protected sealed class Actor { public int Id; public bool Admin; public HashSet<string> Permisos=new(StringComparer.OrdinalIgnoreCase); }
    protected Actor? Identidad(SqlConnection c,SqlTransaction? tx=null) {
        var name=User.Identity?.Name;if(string.IsNullOrWhiteSpace(name)||name.Length>80)return null;
        var rows=Rows(c,tx,@"SELECT u.IdUsuario,r.Codigo Rol,p.Codigo Permiso FROM dbo.T_USUARIO u
LEFT JOIN dbo.T_USUARIO_ROL ur ON ur.IdUsuario=u.IdUsuario
LEFT JOIN dbo.T_ROL r ON r.IdRol=ur.IdRol AND r.Estado=1
LEFT JOIN dbo.T_ROL_PERMISO rp ON rp.IdRol=r.IdRol
LEFT JOIN dbo.T_PERMISO p ON p.IdPermiso=rp.IdPermiso AND p.Estado=1
WHERE u.Usuario=@Usuario AND u.Estado=1 AND u.Bloqueado=0 AND u.DebeCambiarClave=0",false,S("@Usuario",name,80));
        if(rows.Count==0||rows.Select(x=>x["IdUsuario"]).Distinct().Count()!=1)return null;
        var a=new Actor{Id=(int)rows[0]["IdUsuario"]!};foreach(var x in rows){if(string.Equals(x["Rol"] as string,"ADMIN_ERP",StringComparison.OrdinalIgnoreCase))a.Admin=true;if(x["Permiso"] is string p)a.Permisos.Add(p);}return a;
    }
    protected IHashClaveConfiguracion? Hasher => HttpContext.RequestServices.GetService(typeof(IHashClaveConfiguracion)) as IHashClaveConfiguracion;
    protected bool ClaveValida(string? s)=>s!=null&&s.Length>=12&&s.Length<=128;
    protected static bool Longitud(string? s,int max,bool obligatorio=false)=> (!obligatorio||!string.IsNullOrWhiteSpace(s))&&(s==null||s.Trim().Length<=max);
    protected IActionResult Fallo(string message,int status=400)=>StatusCode(status,new{ok=false,mensaje=message});
    protected static bool Protegido(SqlConnection c,SqlTransaction? tx,int id,bool rol){var sql=rol?"SELECT COUNT(*) FROM dbo.T_ROL WHERE IdRol=@id AND Codigo='ADMIN_ERP'":"SELECT COUNT(*) FROM dbo.T_USUARIO_ROL ur JOIN dbo.T_ROL r ON r.IdRol=ur.IdRol WHERE ur.IdUsuario=@id AND r.Codigo='ADMIN_ERP'";using var cmd=Cmd(c,tx,sql,false,I("@id",id));return Convert.ToInt32(cmd.ExecuteScalar())>0;}
    protected static bool Existe(SqlConnection c,SqlTransaction? tx,int id,bool rol){using var cmd=Cmd(c,tx,rol?"SELECT COUNT(*) FROM dbo.T_ROL WHERE IdRol=@id":"SELECT COUNT(*) FROM dbo.T_USUARIO WHERE IdUsuario=@id",false,I("@id",id));return id>0&&Convert.ToInt32(cmd.ExecuteScalar())==1;}
    // Consultas de lectura sobre las tablas existentes; todas las escrituras utilizan SP.
    protected static List<Dictionary<string,object?>> OpcionesAsignacion(SqlConnection c,SqlTransaction? tx,int id,bool rol)=>Rows(c,tx,rol?@"SELECT p.IdPermiso,p.Codigo,p.Nombre,p.Modulo,p.Estado,CONVERT(bit,CASE WHEN rp.IdRol IS NULL THEN 0 ELSE 1 END) Asignado FROM dbo.T_PERMISO p LEFT JOIN dbo.T_ROL_PERMISO rp ON rp.IdPermiso=p.IdPermiso AND rp.IdRol=@id ORDER BY p.Modulo,p.Nombre,p.IdPermiso":@"SELECT r.IdRol,r.Codigo,r.Nombre,r.Estado,CONVERT(bit,CASE WHEN ur.IdUsuario IS NULL THEN 0 ELSE 1 END) Asignado FROM dbo.T_ROL r LEFT JOIN dbo.T_USUARIO_ROL ur ON ur.IdRol=r.IdRol AND ur.IdUsuario=@id ORDER BY r.Nombre,r.IdRol",false,I("@id",id));
    protected static bool Flag(Dictionary<string,object?> r,string k)=>r.TryGetValue(k,out var v)&&v is bool b&&b;
    protected static string Firma(List<Dictionary<string,object?>> rows,bool rol)=>string.Join(",",rows.Where(r=>Flag(r,"Asignado")).Select(r=>(int)r[rol?"IdPermiso":"IdRol"]!).OrderBy(x=>x));
    // V9: los permisos administrativos esenciales ya asignados a ADMIN_ERP son irrenunciables desde este mantenedor.
    private static readonly HashSet<string> CodigosAdminEsenciales=new(StringComparer.OrdinalIgnoreCase){
        "ERP.USUARIOS.VER","ERP.USUARIOS.CREAR","ERP.USUARIOS.EDITAR","ERP.USUARIOS.BLOQUEAR",
        "ERP.USUARIOS.RESETEAR_CLAVE","ERP.ROLES.VER","ERP.ROLES.ADMINISTRAR","ERP.PERMISOS.VER","ERP.AUDITORIA.VER"
    };
    private static bool PermisoAdminFijo(Dictionary<string,object?> r)=>Flag(r,"Asignado")&&r.TryGetValue("Codigo",out var codigo)&&codigo is string s&&CodigosAdminEsenciales.Contains(s);
    protected static string ValidarAsignacion(SqlConnection c,SqlTransaction tx,int id,bool rol,int[]? ids,string? firma,bool confirmar){
        Validar(confirmar&&Existe(c,tx,id,rol));
        var adminRol=rol&&Protegido(c,tx,id,true);
        var rows=OpcionesAsignacion(c,tx,id,rol);
        if(firma==null)firma="";
        if(Firma(rows,rol)!=firma)throw new InvalidOperationException("Las asignaciones cambiaron. Actualice la página.");
        var elegidos=(ids??Array.Empty<int>()).Distinct().OrderBy(x=>x).ToArray();
        var validos=rows.Where(r=>Flag(r,"Estado")&&(rol||!string.Equals(r["Codigo"] as string,"ADMIN_ERP",StringComparison.OrdinalIgnoreCase))).Select(r=>(int)r[rol?"IdPermiso":"IdRol"]!).ToHashSet();
        // V4: conservar ADMIN_ERP si ya pertenece al usuario, nunca concederlo aquí.
        // La asignación protegida no depende de un checkbox ni de datos del cliente.
        var adminExistente=rol?Array.Empty<int>():rows.Where(r=>Flag(r,"Asignado")&&string.Equals(r["Codigo"] as string,"ADMIN_ERP",StringComparison.OrdinalIgnoreCase)).Select(r=>(int)r["IdRol"]!).ToArray();
        Validar(rows.Where(r=>!rol&&adminExistente.Contains((int)r["IdRol"]!)).All(r=>Flag(r,"Estado")));
        validos.UnionWith(adminExistente);
        Validar(elegidos.All(validos.Contains));
        // V9: el servidor recupera los permisos esenciales de la BD, no del formulario.
        // El SP existente acepta únicamente IDs activos; si un esencial está inactivo, rechazar sin cambiar nada.
        var permisosFijos=adminRol?rows.Where(PermisoAdminFijo).ToArray():Array.Empty<Dictionary<string,object?>>();
        Validar(permisosFijos.All(r=>Flag(r,"Estado")));
        return string.Join(",",elegidos.Concat(adminExistente).Concat(permisosFijos.Select(r=>(int)r["IdPermiso"]!)).Distinct().OrderBy(x=>x));
    }
    protected IActionResult Escribir(string permiso,Action<SqlConnection,SqlTransaction,Actor> action){if(!ModelState.IsValid)return Fallo("Datos inválidos.");try{using var c=Abrir();using var tx=c.BeginTransaction(IsolationLevel.Serializable);var a=Identidad(c,tx);if(a==null||!a.Admin||!a.Permisos.Contains(permiso))return Fallo("Acceso no autorizado.",403);var direccion=HttpContext.Connection.RemoteIpAddress;
        if(direccion!=null&&direccion.IsIPv4MappedToIPv6)direccion=direccion.MapToIPv4();
        var ip=direccion?.ToString();
        if(!string.IsNullOrWhiteSpace(ip)&&ip.Length<=45)ContextosIp.Add(c,new ContextoIp(ip));
        try{action(c,tx,a);tx.Commit();}finally{ContextosIp.Remove(c);}return Json(new{ok=true,mensaje="Operación realizada correctamente."});}catch(InvalidOperationException ex){Log.LogWarning(ex,"Operación de seguridad rechazada");return Fallo("Operación no permitida, datos inválidos o cambios concurrentes. Actualice y verifique.");}catch(SqlException ex) when(ex.Number>=51210&&ex.Number<=51216){return ex.Number switch{51210=>Fallo("No tiene autorización para crear usuarios y asignar roles.",403),51211=>Fallo("Datos de alta o modalidad de contraseña inválidos."),51212=>Fallo("Seleccione roles activos y válidos."),51213=>Fallo("El usuario o correo ya está registrado o coincide con otro identificador de acceso.",409),51214=>Fallo("No se pudo confirmar el alta. No se guardaron cambios.",409),51215=>Fallo("La auditoría V11 no está disponible.",503),51216=>Fallo("Para crear un Administrador ERP confirme el acceso administrativo y elija cuenta activa con clave inicial definitiva, si la política lo permite."),_=>Fallo("No se pudo completar el alta.")};}catch(SqlException ex) when(ex.Number==2601||ex.Number==2627){return Fallo("El código o usuario ya existe.",409);}catch(Exception ex){Log.LogError(ex,"Error en administración de seguridad");return Fallo("No se pudo completar la operación. Revise el registro del servidor.",500);}}
    protected IActionResult Mostrar(string seccion,string permiso,string filtro,string estado,int pagina,int tamano,int id,Func<SqlConnection,List<Dictionary<string,object?>>> cargar){
        try{using var c=Abrir();var a=Identidad(c);if(a==null||!a.Permisos.Contains(permiso))return Forbid();if(!new[]{10,25,50,100}.Contains(tamano))tamano=10;var rows=cargar(c);pagina=Math.Max(1,Math.Min(pagina,Math.Max(1,(rows.Count+tamano-1)/tamano)));var m=new SeguridadViewModel{Seccion=seccion,Filtro=filtro,Estado=estado,Pagina=pagina,Tamano=tamano,Total=rows.Count,Id=id,ActorId=a.Id,Escritura=a.Admin,Claves=Hasher!=null,Permisos=a.Permisos,Filas=rows.Skip((pagina-1)*tamano).Take(tamano).ToList()};
        // V12: catálogo exclusivo del modal de alta. No altera las asignaciones existentes.
        if(seccion=="Usuarios"&&a.Admin&&a.Permisos.Contains("ERP.USUARIOS.CREAR")) {
            if(!a.Permisos.Contains("ERP.ROLES.ADMINISTRAR"))m.AltaAviso="Falta el permiso para asignar roles.";
            else {
                using var disponible=Cmd(c,null,"SELECT CASE WHEN OBJECT_ID(N'dbo.SP_USUARIO_CREAR_V12',N'P') IS NOT NULL AND OBJECT_ID(N'dbo.SP_USUARIO_CREAR_CON_SESION',N'P') IS NOT NULL AND HAS_PERMS_BY_NAME(N'dbo.SP_USUARIO_CREAR_CON_SESION',N'OBJECT',N'EXECUTE')=1 AND EXISTS(SELECT 1 FROM sys.parameters WHERE object_id=OBJECT_ID(N'dbo.SP_USUARIO_CREAR_V12',N'P') AND name=N'@ConfirmarAdmin') THEN 1 ELSE 0 END",false);
                if(Convert.ToInt32(disponible.ExecuteScalar())!=1)m.AltaAviso="Falta aplicar el SQL de alta V13/V19 o verificar el permiso EXECUTE de la cuenta de aplicación.";
                else {
                    m.RolesCreacion=Rows(c,null,"SELECT IdRol,Codigo,Nombre FROM dbo.T_ROL WHERE Estado=1 ORDER BY Nombre,IdRol",false);
                    m.AltaDisponible=m.RolesCreacion.Count>0;
                    if(!m.AltaDisponible)m.AltaAviso="No hay roles activos disponibles para el alta.";
                }
            }
        }
        if(seccion=="Usuarios"||seccion=="Roles") {var rol=seccion=="Roles"; var protegidos=Rows(c,null,rol?"SELECT IdRol Id FROM dbo.T_ROL WHERE Codigo='ADMIN_ERP'":"SELECT DISTINCT ur.IdUsuario Id FROM dbo.T_USUARIO_ROL ur JOIN dbo.T_ROL r ON r.IdRol=ur.IdRol WHERE r.Codigo='ADMIN_ERP'",false);m.Protegidos=protegidos.Select(r=>(int)r["Id"]!).ToHashSet();if(id>0){if(!Existe(c,null,id,rol))return NotFound();m.Opciones=OpcionesAsignacion(c,null,id,rol);m.Firma=Firma(m.Opciones,rol);if(rol&&m.Protegidos.Contains(id)){foreach(var opcion in m.Opciones)opcion["PermisoProtegido"]=PermisoAdminFijo(opcion);}}}
        if(seccion=="Permisos"&&id>0){var p=Rows(c,null,"SELECT Nombre FROM dbo.T_PERMISO WHERE IdPermiso=@id",false,I("@id",id));if(p.Count!=1)return NotFound();m.Detalle=Convert.ToString(p[0]["Nombre"])??"";m.Opciones=Rows(c,null,"SELECT r.Codigo,r.Nombre,r.Estado FROM dbo.T_ROL r JOIN dbo.T_ROL_PERMISO rp ON rp.IdRol=r.IdRol WHERE rp.IdPermiso=@id ORDER BY r.Nombre",false,I("@id",id));}
        return View("~/Views/Configuracion/"+seccion+"/Index.cshtml",m);}catch(Exception ex){Log.LogError(ex,"Error consultando seguridad");return StatusCode(500,"No se pudo consultar seguridad.");}}
    protected static bool? EstadoFiltro(string? estado)=>estado=="1"?true:estado=="0"?false:(bool?)null;
    protected static string Cortar(string? s,int n)=> (s??"").Trim().Substring(0,Math.Min((s??"").Trim().Length,n));
    protected static void Validar(bool ok){if(!ok)throw new InvalidOperationException("Validación de seguridad");}
}

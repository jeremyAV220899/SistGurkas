using System;
using System.Data;
using System.ComponentModel.DataAnnotations;
using SistGurkas.Services.Seguridad;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
namespace SistGurkas.Controllers;
[Route("Configuracion/Usuarios")]
public sealed class UsuariosController : SeguridadBaseController
{
 private readonly SeguridadAuthService _auth;
 public UsuariosController(IConfiguration c,ILogger<UsuariosController> l,SeguridadAuthService auth):base(c,l){_auth=auth;}
 [HttpGet("")][HttpGet("Index")] public IActionResult Index(string filtro="",string estado="",int pagina=1,int tamano=10,int id=0)=>Mostrar("Usuarios","ERP.USUARIOS.VER",Cortar(filtro,150),estado,pagina,tamano,id,c=>{
     var filas=Rows(c,null,"dbo.SP_USUARIO_LISTAR",true,S("@Filtro",Cortar(filtro,150),150),B("@Estado",EstadoFiltro(estado)));
     var politicas=Rows(c,null,"dbo.SP_USUARIO_CONFIGURACION_SESION_LISTAR",true).ToDictionary(r=>(int)r["IdUsuario"]!,r=>(int)r["MinutosInactividad"]!);
     foreach(var fila in filas) fila["MinutosInactividad"]=politicas.TryGetValue((int)fila["IdUsuario"]!,out var minutos)?minutos:60;
     return filas;
 });
 [HttpPost("Crear")]
 public IActionResult Crear(string? usuario,string? correo,string? nombres,string? apellidos,string? clave,string? confirmarClave,int[]? ids,string? modoClave,int? minutosInactividad,bool confirmarAdmin=false)
 {
     return Escribir("ERP.USUARIOS.CREAR",(c,t,a)=>{
         Validar(a.Permisos.Contains("ERP.ROLES.ADMINISTRAR"));
         Validar(minutosInactividad is 0 or 60 or 90 or 120 or 180);
         Validar(Longitud(usuario,80,true)&&Longitud(correo,180)&&Longitud(nombres,150,true)&&Longitud(apellidos,150,true));
         Validar(string.IsNullOrWhiteSpace(correo)||new EmailAddressAttribute().IsValid(correo.Trim()));
         Validar(ClaveValida(clave)&&!string.IsNullOrWhiteSpace(clave)&&string.Equals(clave,confirmarClave,StringComparison.Ordinal));
         // No inferir que existe un flujo de cambio de clave. La modalidad debe elegirse explícitamente.
         Validar(modoClave=="PENDIENTE"||modoClave=="DEFINITIVA");
         Validar(ids!=null&&ids.Length>=1&&ids.Length<=200&&ids.All(x=>x>0));
         var elegidos=ids!.Distinct().OrderBy(x=>x).ToArray();
         var opciones=OpcionesAsignacion(c,t,0,false).Where(r=>Flag(r,"Estado")).ToArray();
         var validos=opciones.Select(r=>(int)r["IdRol"]!).ToHashSet();
         Validar(elegidos.All(validos.Contains));
         // V13: solo en alta nueva, con confirmación expresa. No dejar una cuenta protegida inactiva.
         var esAdmin=opciones.Any(r=>elegidos.Contains((int)r["IdRol"]!)&&string.Equals(r["Codigo"] as string,"ADMIN_ERP",StringComparison.OrdinalIgnoreCase));
         Validar(!esAdmin||(confirmarAdmin&&modoClave=="DEFINITIVA"));
         var hash=_auth.GenerarHashParaAlta(usuario!.Trim(),clave!);
         Validar(Longitud(hash,500,true));
         var direccion=HttpContext.Connection.RemoteIpAddress;
         if(direccion!=null&&direccion.IsIPv4MappedToIPv6)direccion=direccion.MapToIPv4();
         var ip=direccion?.ToString();
         if(ip!=null&&ip.Length>45)ip=null;
         Run(c,t,"dbo.SP_USUARIO_CREAR_CON_SESION",S("@Usuario",usuario,80),S("@Correo",correo,180),
             S("@Nombres",nombres,150),S("@Apellidos",apellidos,150),P("@PasswordHash",SqlDbType.NVarChar,hash,500),
             S("@ModoClave",modoClave,20),P("@IdsRoles",SqlDbType.NVarChar,string.Join(",",elegidos),-1),I("@ActorUsuarioId",a.Id),S("@IP",ip,45),B("@ConfirmarAdmin",confirmarAdmin),I("@MinutosInactividad",minutosInactividad));
     });
 }
 [HttpPost("Editar")]
 public IActionResult Editar(int id,string? correo,string? nombres,string? apellidos,int? minutosInactividad,bool cambiarClave=false,string? claveActual=null,string? nuevaClave=null,string? confirmarNuevaClave=null)
 {
 bool requiereIngreso=false;
 var resultado=Escribir("ERP.USUARIOS.EDITAR",(c,t,a)=>{
     Validar(Existe(c,t,id,false)&&(minutosInactividad is 0 or 60 or 90 or 120 or 180));
     var protegido=Protegido(c,t,id,false);
     if(cambiarClave) {
         Validar(a.Permisos.Contains("ERP.USUARIOS.RESETEAR_CLAVE")&&(!protegido||id==a.Id));
         Validar(ClaveValida(nuevaClave)&&!string.IsNullOrWhiteSpace(nuevaClave)&&string.Equals(nuevaClave,confirmarNuevaClave,StringComparison.Ordinal));
         Validar(id==a.Id?(!string.IsNullOrEmpty(claveActual)&&claveActual.Length<=128):string.IsNullOrEmpty(claveActual));
     } else Validar(string.IsNullOrEmpty(claveActual)&&string.IsNullOrEmpty(nuevaClave)&&string.IsNullOrEmpty(confirmarNuevaClave));
     if(protegido) {
         // ADMIN_ERP conserva la protección de datos; su propia clave se puede cambiar.
         Validar(correo==null&&nombres==null&&apellidos==null);
     } else {
         Validar(Longitud(correo,180)&&Longitud(nombres,150)&&Longitud(apellidos,150));
         var rows=Rows(c,t,"SELECT PersonalId FROM dbo.T_USUARIO WHERE IdUsuario=@id",false,I("@id",id));
         Validar(rows.Count==1);
         Run(c,t,"dbo.SP_USUARIO_EDITAR",I("@IdUsuario",id),S("@Correo",correo,180),S("@Nombres",nombres,150),S("@Apellidos",apellidos,150),I("@PersonalId",(int?)rows[0]["PersonalId"]),I("@ActorUsuarioId",a.Id));
     }
     var direccion=HttpContext.Connection.RemoteIpAddress;
     if(direccion!=null&&direccion.IsIPv4MappedToIPv6)direccion=direccion.MapToIPv4();
     var ip=direccion?.ToString();if(ip!=null&&ip.Length>45)ip=null;
     Run(c,t,"dbo.SP_USUARIO_CONFIGURACION_SESION_GUARDAR",I("@IdUsuario",id),I("@MinutosInactividad",minutosInactividad),I("@ActorUsuarioId",a.Id),S("@IP",ip,45));
     if(cambiarClave) {
         var datos=Rows(c,t,"dbo.SP_USUARIO_CLAVE_PREPARAR",true,I("@IdUsuario",id),I("@ActorUsuarioId",a.Id));
         Validar(datos.Count==1&&datos[0]["Usuario"] is string);
         var cuenta=(string)datos[0]["Usuario"]!;
         var anterior=datos[0]["PasswordHash"] as string;
         if(id==a.Id) Validar(anterior!=null&&_auth.VerificarClaveActual(cuenta,anterior,claveActual!));
         // No usar el SP de reset antiguo, que desbloquea cuentas.
         var hash=_auth.GenerarHashParaAlta(cuenta,nuevaClave!);
         Run(c,t,"dbo.SP_USUARIO_CLAVE_CAMBIAR",I("@IdUsuario",id),P("@PasswordHash",SqlDbType.NVarChar,hash,500),P("@HashAnterior",SqlDbType.NVarChar,anterior,500),I("@ActorUsuarioId",a.Id),S("@IP",ip,45));
         requiereIngreso=id==a.Id;
     }
 });
 if(requiereIngreso&&resultado is JsonResult) return Json(new{ok=true,mensaje="Contraseña actualizada. Inicie sesión nuevamente.",requiereIngreso=true});
 return resultado;
 }
 [HttpPost("Estado")] public IActionResult Estado(int id,bool? estado)=>Escribir("ERP.USUARIOS.EDITAR",(c,t,a)=>{Validar(estado.HasValue&&Existe(c,t,id,false)&&id!=a.Id&&!Protegido(c,t,id,false));Run(c,t,"dbo.SP_USUARIO_ESTADO",I("@IdUsuario",id),B("@Estado",estado),I("@ActorUsuarioId",a.Id));});
 [HttpPost("Desbloquear")] public IActionResult Desbloquear(int id)=>Escribir("ERP.USUARIOS.BLOQUEAR",(c,t,a)=>{Validar(Existe(c,t,id,false)&&!Protegido(c,t,id,false));Run(c,t,"dbo.SP_USUARIO_DESBLOQUEAR",I("@IdUsuario",id),I("@ActorUsuarioId",a.Id));});
 [HttpPost("Resetear")] public IActionResult Resetear(int id,string clave)=>Escribir("ERP.USUARIOS.RESETEAR_CLAVE",(c,t,a)=>{Validar(Existe(c,t,id,false)&&!Protegido(c,t,id,false)&&Hasher!=null&&ClaveValida(clave));var hash=Hasher!.Generar(clave);Validar(Longitud(hash,500,true));Run(c,t,"dbo.SP_USUARIO_PASSWORD_HASH_ACTUALIZAR",I("@IdUsuario",id),P("@PasswordHash",SqlDbType.NVarChar,hash,500),B("@DebeCambiarClave",true),I("@ActorUsuarioId",a.Id));});
 [HttpPost("Asignar")] public IActionResult Asignar(int id,int[]? ids,string? firma,bool confirmar)=>Escribir("ERP.ROLES.ADMINISTRAR",(c,t,a)=>{var csv=ValidarAsignacion(c,t,id,false,ids,firma,confirmar);Run(c,t,"dbo.SP_USUARIO_ROLES_REEMPLAZAR",I("@IdUsuario",id),P("@IdsRoles",System.Data.SqlDbType.NVarChar,csv,-1),I("@ActorUsuarioId",a.Id));Validar(Firma(OpcionesAsignacion(c,t,id,false),false)==csv);});
}

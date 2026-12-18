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
 [HttpGet("")][HttpGet("Index")] public IActionResult Index(string filtro="",string estado="",int pagina=1,int tamano=10,int id=0)=>Mostrar("Usuarios","ERP.USUARIOS.VER",Cortar(filtro,150),estado,pagina,tamano,id,c=>Rows(c,null,"dbo.SP_USUARIO_LISTAR",true,S("@Filtro",Cortar(filtro,150),150),B("@Estado",EstadoFiltro(estado))));
 [HttpPost("Crear")]
 public IActionResult Crear(string? usuario,string? correo,string? nombres,string? apellidos,string? clave,string? confirmarClave,int[]? ids,string? modoClave,bool confirmarAdmin=false)
 {
     return Escribir("ERP.USUARIOS.CREAR",(c,t,a)=>{
         Validar(a.Permisos.Contains("ERP.ROLES.ADMINISTRAR"));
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
         Run(c,t,"dbo.SP_USUARIO_CREAR_V12",S("@Usuario",usuario,80),S("@Correo",correo,180),
             S("@Nombres",nombres,150),S("@Apellidos",apellidos,150),P("@PasswordHash",SqlDbType.NVarChar,hash,500),
             S("@ModoClave",modoClave,20),P("@IdsRoles",SqlDbType.NVarChar,string.Join(",",elegidos),-1),I("@ActorUsuarioId",a.Id),S("@IP",ip,45),B("@ConfirmarAdmin",confirmarAdmin));
     });
 }
 [HttpPost("Editar")] public IActionResult Editar(int id,string? correo,string? nombres,string? apellidos)=>Escribir("ERP.USUARIOS.EDITAR",(c,t,a)=>{Validar(Existe(c,t,id,false)&&!Protegido(c,t,id,false)&&Longitud(correo,180)&&Longitud(nombres,150)&&Longitud(apellidos,150));var rows=Rows(c,t,"SELECT PersonalId FROM dbo.T_USUARIO WHERE IdUsuario=@id",false,I("@id",id));Validar(rows.Count==1);Run(c,t,"dbo.SP_USUARIO_EDITAR",I("@IdUsuario",id),S("@Correo",correo,180),S("@Nombres",nombres,150),S("@Apellidos",apellidos,150),I("@PersonalId",(int?)rows[0]["PersonalId"]),I("@ActorUsuarioId",a.Id));});
 [HttpPost("Estado")] public IActionResult Estado(int id,bool? estado)=>Escribir("ERP.USUARIOS.EDITAR",(c,t,a)=>{Validar(estado.HasValue&&Existe(c,t,id,false)&&id!=a.Id&&!Protegido(c,t,id,false));Run(c,t,"dbo.SP_USUARIO_ESTADO",I("@IdUsuario",id),B("@Estado",estado),I("@ActorUsuarioId",a.Id));});
 [HttpPost("Desbloquear")] public IActionResult Desbloquear(int id)=>Escribir("ERP.USUARIOS.BLOQUEAR",(c,t,a)=>{Validar(Existe(c,t,id,false)&&!Protegido(c,t,id,false));Run(c,t,"dbo.SP_USUARIO_DESBLOQUEAR",I("@IdUsuario",id),I("@ActorUsuarioId",a.Id));});
 [HttpPost("Resetear")] public IActionResult Resetear(int id,string clave)=>Escribir("ERP.USUARIOS.RESETEAR_CLAVE",(c,t,a)=>{Validar(Existe(c,t,id,false)&&!Protegido(c,t,id,false)&&Hasher!=null&&ClaveValida(clave));var hash=Hasher!.Generar(clave);Validar(Longitud(hash,500,true));Run(c,t,"dbo.SP_USUARIO_PASSWORD_HASH_ACTUALIZAR",I("@IdUsuario",id),P("@PasswordHash",SqlDbType.NVarChar,hash,500),B("@DebeCambiarClave",true),I("@ActorUsuarioId",a.Id));});
 [HttpPost("Asignar")] public IActionResult Asignar(int id,int[]? ids,string? firma,bool confirmar)=>Escribir("ERP.ROLES.ADMINISTRAR",(c,t,a)=>{var csv=ValidarAsignacion(c,t,id,false,ids,firma,confirmar);Run(c,t,"dbo.SP_USUARIO_ROLES_REEMPLAZAR",I("@IdUsuario",id),P("@IdsRoles",System.Data.SqlDbType.NVarChar,csv,-1),I("@ActorUsuarioId",a.Id));Validar(Firma(OpcionesAsignacion(c,t,id,false),false)==csv);});
}

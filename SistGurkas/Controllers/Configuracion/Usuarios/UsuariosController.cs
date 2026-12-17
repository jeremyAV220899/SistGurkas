using System;
using System.Data;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
namespace SistGurkas.Controllers;
[Route("Configuracion/Usuarios")]
public sealed class UsuariosController : SeguridadBaseController
{
 public UsuariosController(IConfiguration c,ILogger<UsuariosController> l):base(c,l){}
 [HttpGet("")][HttpGet("Index")] public IActionResult Index(string filtro="",string estado="",int pagina=1,int tamano=10,int id=0)=>Mostrar("Usuarios","ERP.USUARIOS.VER",Cortar(filtro,150),estado,pagina,tamano,id,c=>Rows(c,null,"dbo.SP_USUARIO_LISTAR",true,S("@Filtro",Cortar(filtro,150),150),B("@Estado",EstadoFiltro(estado))));
 [HttpPost("Crear")] public IActionResult Crear(string usuario,string? correo,string? nombres,string? apellidos,string clave)=>Escribir("ERP.USUARIOS.CREAR",(c,t,a)=>{Validar(Hasher!=null&&ClaveValida(clave)&&Longitud(usuario,80,true)&&Longitud(correo,180)&&Longitud(nombres,150)&&Longitud(apellidos,150));var hash=Hasher!.Generar(clave);Validar(Longitud(hash,500,true));Run(c,t,"dbo.SP_USUARIO_CREAR",S("@Usuario",usuario,80),S("@Correo",correo,180),P("@PasswordHash",SqlDbType.NVarChar,hash,500),S("@Nombres",nombres,150),S("@Apellidos",apellidos,150),B("@DebeCambiarClave",true),I("@CreadoPor",a.Id));});
 [HttpPost("Editar")] public IActionResult Editar(int id,string? correo,string? nombres,string? apellidos)=>Escribir("ERP.USUARIOS.EDITAR",(c,t,a)=>{Validar(Existe(c,t,id,false)&&!Protegido(c,t,id,false)&&Longitud(correo,180)&&Longitud(nombres,150)&&Longitud(apellidos,150));var rows=Rows(c,t,"SELECT PersonalId FROM dbo.T_USUARIO WHERE IdUsuario=@id",false,I("@id",id));Validar(rows.Count==1);Run(c,t,"dbo.SP_USUARIO_EDITAR",I("@IdUsuario",id),S("@Correo",correo,180),S("@Nombres",nombres,150),S("@Apellidos",apellidos,150),I("@PersonalId",(int?)rows[0]["PersonalId"]),I("@ActorUsuarioId",a.Id));});
 [HttpPost("Estado")] public IActionResult Estado(int id,bool? estado)=>Escribir("ERP.USUARIOS.EDITAR",(c,t,a)=>{Validar(estado.HasValue&&Existe(c,t,id,false)&&id!=a.Id&&!Protegido(c,t,id,false));Run(c,t,"dbo.SP_USUARIO_ESTADO",I("@IdUsuario",id),B("@Estado",estado),I("@ActorUsuarioId",a.Id));});
 [HttpPost("Desbloquear")] public IActionResult Desbloquear(int id)=>Escribir("ERP.USUARIOS.BLOQUEAR",(c,t,a)=>{Validar(Existe(c,t,id,false)&&!Protegido(c,t,id,false));Run(c,t,"dbo.SP_USUARIO_DESBLOQUEAR",I("@IdUsuario",id),I("@ActorUsuarioId",a.Id));});
 [HttpPost("Resetear")] public IActionResult Resetear(int id,string clave)=>Escribir("ERP.USUARIOS.RESETEAR_CLAVE",(c,t,a)=>{Validar(Existe(c,t,id,false)&&!Protegido(c,t,id,false)&&Hasher!=null&&ClaveValida(clave));var hash=Hasher!.Generar(clave);Validar(Longitud(hash,500,true));Run(c,t,"dbo.SP_USUARIO_PASSWORD_HASH_ACTUALIZAR",I("@IdUsuario",id),P("@PasswordHash",SqlDbType.NVarChar,hash,500),B("@DebeCambiarClave",true),I("@ActorUsuarioId",a.Id));});
 [HttpPost("Asignar")] public IActionResult Asignar(int id,int[]? ids,string? firma,bool confirmar)=>Escribir("ERP.ROLES.ADMINISTRAR",(c,t,a)=>{var csv=ValidarAsignacion(c,t,id,false,ids,firma,confirmar);Run(c,t,"dbo.SP_USUARIO_ROLES_REEMPLAZAR",I("@IdUsuario",id),P("@IdsRoles",System.Data.SqlDbType.NVarChar,csv,-1),I("@ActorUsuarioId",a.Id));Validar(Firma(OpcionesAsignacion(c,t,id,false),false)==csv);});
}

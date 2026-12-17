using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
namespace SistGurkas.Controllers;
[Route("Configuracion/Roles")]
public sealed class RolesController : SeguridadBaseController
{
 public RolesController(IConfiguration c,ILogger<RolesController> l):base(c,l){}
 [HttpGet("")][HttpGet("Index")] public IActionResult Index(string filtro="",string estado="",int pagina=1,int tamano=10,int id=0)=>Mostrar("Roles","ERP.ROLES.VER",Cortar(filtro,120),estado,pagina,tamano,id,c=>Rows(c,null,"dbo.SP_ROL_LISTAR",true,S("@Filtro",Cortar(filtro,120),120),B("@Estado",EstadoFiltro(estado))));
 [HttpPost("Crear")] public IActionResult Crear(string codigo,string nombre,string? descripcion)
 {
     if(string.IsNullOrEmpty(codigo)||codigo.Length>60||codigo.Any(ch=>char.IsWhiteSpace(ch)||ch=='\uFEFF')||!string.Equals(codigo,codigo.ToUpperInvariant(),StringComparison.Ordinal))
         return Fallo("El código del rol debe estar en mayúsculas, sin espacios y tener entre 1 y 60 caracteres.");
     return Escribir("ERP.ROLES.ADMINISTRAR",(c,t,a)=>{Validar(Longitud(codigo,60,true)&&Longitud(nombre,120,true)&&Longitud(descripcion,300)&&!string.Equals(codigo.Trim(),"ADMIN_ERP",StringComparison.OrdinalIgnoreCase));Run(c,t,"dbo.SP_ROL_CREAR",S("@Codigo",codigo,60),S("@Nombre",nombre,120),S("@Descripcion",descripcion,300));});
 }
 [HttpPost("Editar")] public IActionResult Editar(int id,string nombre,string? descripcion,bool? estado)=>Escribir("ERP.ROLES.ADMINISTRAR",(c,t,a)=>{Validar(estado.HasValue&&Existe(c,t,id,true)&&!Protegido(c,t,id,true)&&Longitud(nombre,120,true)&&Longitud(descripcion,300));Run(c,t,"dbo.SP_ROL_EDITAR",I("@IdRol",id),S("@Nombre",nombre,120),S("@Descripcion",descripcion,300),B("@Estado",estado));});
 [HttpPost("Asignar")] public IActionResult Asignar(int id,int[]? ids,string? firma,bool confirmar)=>Escribir("ERP.ROLES.ADMINISTRAR",(c,t,a)=>{var csv=ValidarAsignacion(c,t,id,true,ids,firma,confirmar);Run(c,t,"dbo.SP_ROL_PERMISOS_REEMPLAZAR",I("@IdRol",id),P("@IdsPermisos",System.Data.SqlDbType.NVarChar,csv,-1),I("@ActorUsuarioId",a.Id));Validar(Firma(OpcionesAsignacion(c,t,id,true),true)==csv);});
}

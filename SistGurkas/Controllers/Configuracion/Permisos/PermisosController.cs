using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
namespace SistGurkas.Controllers;
[Route("Configuracion/Permisos")]
public sealed class PermisosController : SeguridadBaseController
{
 public PermisosController(IConfiguration c,ILogger<PermisosController> l):base(c,l){}
 [HttpGet("")][HttpGet("Index")] public IActionResult Index(string filtro="",string estado="",int pagina=1,int tamano=10,int id=0)=>Mostrar("Permisos","ERP.PERMISOS.VER",Cortar(filtro,150),estado,pagina,tamano,id,c=>Rows(c,null,"dbo.SP_PERMISO_LISTAR",true,S("@Filtro",Cortar(filtro,150),150),B("@Estado",EstadoFiltro(estado))));
 [HttpPost("Crear")] public IActionResult Crear(string codigo,string nombre,string modulo,string? descripcion)
 {
     if(string.IsNullOrEmpty(codigo)||codigo.Length>150||!Regex.IsMatch(codigo,@"\A[A-Z0-9_]+(?:\.[A-Z0-9_]+)*\z"))
         return Fallo("El código debe estar en mayúsculas, sin espacios, con letras A-Z, números, puntos o guion bajo; máximo 150 caracteres.");
     return Escribir("ERP.ROLES.ADMINISTRAR",(c,t,a)=>{
         Validar(a.Permisos.Contains("ERP.PERMISOS.VER")&&Longitud(nombre,150,true)&&Longitud(modulo,80,true)&&Longitud(descripcion,300));
         Run(c,t,"dbo.SP_PERMISO_CREAR",S("@Codigo",codigo,150),S("@Nombre",nombre,150),S("@Modulo",modulo,80),S("@Descripcion",descripcion,300),I("@ActorUsuarioId",a.Id));
     });
 }
}

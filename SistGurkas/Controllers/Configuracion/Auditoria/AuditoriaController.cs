using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
namespace SistGurkas.Controllers;
[Route("Configuracion/Auditoria")]
public sealed class AuditoriaController : SeguridadBaseController
{
 public AuditoriaController(IConfiguration c,ILogger<AuditoriaController> l):base(c,l){}
 [HttpGet("")][HttpGet("Index")] public IActionResult Index(string filtro="",string estado="",int pagina=1,int tamano=10)=>Mostrar("Auditoria","ERP.AUDITORIA.VER",Cortar(filtro,150),estado,pagina,tamano,0,c=>Rows(c,null,"dbo.SP_USUARIO_AUDITORIA_LISTAR",true,S("@Evento",Cortar(filtro,80),80),I("@Top",1000)));
}

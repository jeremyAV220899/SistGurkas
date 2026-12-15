using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
namespace SistGurkas.Controllers;
[AllowAnonymous]
[Route("Configuracion/Reclutamiento/Areas")]
public class AreasController : CatalogosConfiguracionBase {
 public AreasController(IConfiguration config):base(config){}
 [HttpGet("")][HttpGet("Index")]
 public async Task<IActionResult> Index(string? buscar=null,string? estado=null,int idArea=0) {

  return View("~/Views/Configuracion/Reclutamiento/Areas/Index.cshtml",await Cargar(buscar,estado,idArea));
 }
 [HttpPost("Guardar")][ValidateAntiForgeryToken]
 public Task<IActionResult> Guardar(int id,string? codigo,string? nombre,int idArea=0) {

  codigo=codigo?.Trim().ToUpperInvariant(); nombre=nombre?.Trim();
  if(!ModelState.IsValid || id<0 || string.IsNullOrWhiteSpace(codigo)||codigo.Length>20||string.IsNullOrWhiteSpace(nombre)||nombre.Length>150) return Task.FromResult(Error("Complete los campos obligatorios y revise las longitudes."));
  return GuardarCambio(@"IF @id>0 AND NOT EXISTS(SELECT 1 FROM dbo.Area WHERE IdArea=@id) THROW 51000,N'Registro no encontrado.',1; IF @id=0 BEGIN INSERT dbo.Area(CodArea,NombreArea) VALUES(@codigo,@nombre); SET @id=CONVERT(int,SCOPE_IDENTITY()); END ELSE UPDATE dbo.Area SET CodArea=@codigo,NombreArea=@nombre WHERE IdArea=@id; ",id,idArea,codigo,nombre);
 }
 [HttpPost("Estado")][ValidateAntiForgeryToken]
 public Task<IActionResult> Estado(int id,bool valor) {

  if(!ModelState.IsValid || id<=0) return Task.FromResult(Error("Solicitud inválida."));
  return GuardarCambio(@"IF NOT EXISTS(SELECT 1 FROM dbo.Area WHERE IdArea=@id) THROW 51000,N'Área no encontrada.',1; IF @valor=0 AND EXISTS(SELECT 1 FROM dbo.Puesto WHERE IdArea=@id AND Activo=1) THROW 51000,N'Desactive primero los puestos activos del área.',1; UPDATE dbo.Area SET Activo=@valor,Disponible=CASE WHEN @valor=0 THEN 0 ELSE Disponible END WHERE IdArea=@id; ",id,valor:valor);
 }
 [HttpPost("Reclutamiento")][ValidateAntiForgeryToken]
 public Task<IActionResult> Reclutamiento(int id,bool valor) {
  if(!ModelState.IsValid || id<=0) return Task.FromResult(Error("Solicitud inválida."));
  return GuardarCambio(@"IF NOT EXISTS(SELECT 1 FROM dbo.Area WHERE IdArea=@id) THROW 51000,N'Área no encontrada.',1;
 IF @valor=1 AND NOT EXISTS(SELECT 1 FROM dbo.Area WHERE IdArea=@id AND Activo=1) THROW 51000,N'El área debe estar activa.',1;
 UPDATE dbo.Area SET Disponible=@valor WHERE IdArea=@id;",id,valor:valor);
 }
}

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
namespace SistGurkas.Controllers;
[AllowAnonymous]
[Route("Configuracion/Reclutamiento/Puestos")]
public class PuestosController : CatalogosConfiguracionBase {
 public PuestosController(IConfiguration config):base(config){}
 [HttpGet("")][HttpGet("Index")]
 public async Task<IActionResult> Index(string? buscar=null,string? estado=null,int idArea=0) {

  return View("~/Views/Configuracion/Reclutamiento/Puestos/Index.cshtml",await Cargar(buscar,estado,idArea));
 }
 [HttpPost("Guardar")][ValidateAntiForgeryToken]
 public Task<IActionResult> Guardar(int id,string? codigo,string? nombre,int idArea=0) {

  codigo=codigo?.Trim().ToUpperInvariant(); nombre=nombre?.Trim();
  if(!ModelState.IsValid || id<0 || string.IsNullOrWhiteSpace(codigo)||codigo.Length>20||string.IsNullOrWhiteSpace(nombre)||nombre.Length>200||idArea<=0) return Task.FromResult(Error("Complete los campos obligatorios y revise las longitudes."));
  return GuardarCambio(@"IF @id>0 AND NOT EXISTS(SELECT 1 FROM dbo.Puesto WHERE IdPuesto=@id) THROW 51000,N'Registro no encontrado.',1; IF NOT EXISTS(SELECT 1 FROM dbo.Area WHERE IdArea=@area AND (Activo=1 OR EXISTS(SELECT 1 FROM dbo.Puesto WHERE IdPuesto=@id AND IdArea=@area AND Activo=0))) THROW 51000,N'Seleccione un área activa.',1; IF @id=0 BEGIN INSERT dbo.Puesto(IdArea,CodPuesto,NombrePuesto) VALUES(@area,@codigo,@nombre); SET @id=CONVERT(int,SCOPE_IDENTITY()); END ELSE UPDATE dbo.Puesto SET IdArea=@area,CodPuesto=@codigo,NombrePuesto=@nombre,Disponible=CASE WHEN IdArea<>@area THEN 0 ELSE Disponible END WHERE IdPuesto=@id; ",id,idArea,codigo,nombre);
 }
 [HttpPost("Estado")][ValidateAntiForgeryToken]
 public Task<IActionResult> Estado(int id,bool valor) {

  if(!ModelState.IsValid || id<=0) return Task.FromResult(Error("Solicitud inválida."));
  return GuardarCambio(@"IF NOT EXISTS(SELECT 1 FROM dbo.Puesto WHERE IdPuesto=@id) THROW 51000,N'Puesto no encontrado.',1; IF @valor=1 AND NOT EXISTS(SELECT 1 FROM dbo.Puesto p JOIN dbo.Area a ON a.IdArea=p.IdArea WHERE p.IdPuesto=@id AND a.Activo=1) THROW 51000,N'El área debe estar activa.',1; UPDATE dbo.Puesto SET Activo=@valor,Disponible=CASE WHEN @valor=0 THEN 0 ELSE Disponible END WHERE IdPuesto=@id; ",id,valor:valor);
 }
 [HttpPost("Reclutamiento")][ValidateAntiForgeryToken]
 public Task<IActionResult> Reclutamiento(int id,bool valor) {
  if(!ModelState.IsValid || id<=0) return Task.FromResult(Error("Solicitud inválida."));
  return GuardarCambio(@"IF NOT EXISTS(SELECT 1 FROM dbo.Puesto WHERE IdPuesto=@id) THROW 51000,N'Puesto no encontrado.',1;
 IF @valor=1 AND NOT EXISTS(SELECT 1 FROM dbo.Puesto p JOIN dbo.Area a ON a.IdArea=p.IdArea WHERE p.IdPuesto=@id AND p.Activo=1 AND a.Activo=1) THROW 51000,N'El puesto y su área deben estar activos.',1;
 IF @valor=1 AND NOT EXISTS(SELECT 1 FROM dbo.Puesto p JOIN dbo.Area a ON a.IdArea=p.IdArea WHERE p.IdPuesto=@id AND a.Disponible=1) THROW 51000,N'Primero habilite el área para reclutamiento.',1;
 UPDATE dbo.Puesto SET Disponible=@valor WHERE IdPuesto=@id;",id,valor:valor);
 }
}

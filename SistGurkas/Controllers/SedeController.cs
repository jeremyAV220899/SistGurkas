using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistGurkas.Models.Estructura;
using SistGurkas.Services.Estructura;
namespace SistGurkas.Controllers;

[Authorize]
public sealed class SedeController(IUnidadSedeService svc) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? codigoUnidad)
    {
        ViewBag.CodigoUnidad=codigoUnidad;
        ViewBag.Unidades=await svc.UnidadesOpcion();
        return View(await svc.Sedes(codigoUnidad));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear(SedeCrearVm q)
    {
        if (!ModelState.IsValid) TempData["Error"]="Selecciona la unidad y completa el nombre de la sede.";
        else try { var id=await svc.CrearSede(q); TempData["Exito"]=$"Sede creada correctamente. ID {id}. El código fue generado automáticamente."; }
        catch(Exception ex) { TempData["Error"]="No se pudo registrar la sede: "+ex.Message; }
        return RedirectToAction(nameof(Index),new{codigoUnidad=q.CodigoUnidad});
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Editar(SedeEditarVm q)
    {
        if (!ModelState.IsValid) TempData["Error"]="Revisa los datos de la sede.";
        else try { await svc.EditarSede(q); TempData["Exito"]="Sede actualizada correctamente."; }
        catch(Exception ex) { TempData["Error"]="No se pudo actualizar la sede: "+ex.Message; }
        return RedirectToAction(nameof(Index),new{codigoUnidad=q.CodigoUnidad});
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CambiarEstadoUbicacion(UbicacionGeoEstadoVm q)
    {
        try { await svc.CambiarEstadoUbicacion(q); TempData["Exito"]="Estado de ubicación actualizado."; }
        catch(Exception ex) { TempData["Error"]="No se pudo actualizar la ubicación: "+ex.Message; }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet] public async Task<IActionResult> Ubicaciones(int id) => Json(await svc.Ubicaciones("SEDE",id));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearUbicacion(UbicacionGeoCrearVm q)
    {
        q.TipoEntidad="SEDE";
        try { await svc.CrearUbicacion(q); TempData["Exito"]="Ubicación geográfica registrada."; }
        catch(Exception ex) { TempData["Error"]="No se pudo registrar la ubicación: "+ex.Message; }
        return RedirectToAction(nameof(Index));
    }
}

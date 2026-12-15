using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistGurkas.Models.Estructura;
using SistGurkas.Services.Estructura;
namespace SistGurkas.Controllers;

[Authorize]
public sealed class UnidadController(IUnidadSedeService svc) : Controller
{
    [HttpGet] public async Task<IActionResult> Index() => View(await svc.Unidades());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear(UnidadCrearVm q)
    {
        if (!ModelState.IsValid) { TempData["Error"]="Revisa los campos obligatorios de la unidad."; return RedirectToAction(nameof(Index)); }
        try { var id=await svc.CrearUnidad(q); TempData["Exito"]=$"Unidad creada correctamente. ID {id}. El código fue generado automáticamente."; }
        catch(Exception ex) { TempData["Error"]="No se pudo registrar la unidad: "+ex.Message; }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Editar(UnidadEditarVm q)
    {
        if (!ModelState.IsValid) TempData["Error"]="Revisa los datos de la unidad.";
        else try { await svc.EditarUnidad(q); TempData["Exito"]="Unidad actualizada correctamente."; }
        catch(Exception ex) { TempData["Error"]="No se pudo actualizar la unidad: "+ex.Message; }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CambiarEstadoUbicacion(UbicacionGeoEstadoVm q)
    {
        try { await svc.CambiarEstadoUbicacion(q); TempData["Exito"]="Estado de ubicación actualizado."; }
        catch(Exception ex) { TempData["Error"]="No se pudo actualizar la ubicación: "+ex.Message; }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet] public async Task<IActionResult> Ubicaciones(int id) => Json(await svc.Ubicaciones("UNIDAD",id));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearUbicacion(UbicacionGeoCrearVm q)
    {
        q.TipoEntidad="UNIDAD";
        try { await svc.CrearUbicacion(q); TempData["Exito"]="Ubicación geográfica registrada."; }
        catch(Exception ex) { TempData["Error"]="No se pudo registrar la ubicación: "+ex.Message; }
        return RedirectToAction(nameof(Index));
    }
}

using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistGurkas.Models.Acceso;
using SistGurkas.Services.Seguridad;
using System.Security.Claims;

namespace SistGurkas.Controllers.Acceso;

public class AccesoController : Controller
{
    private readonly SeguridadAuthService _auth;
    public AccesoController(SeguridadAuthService auth) => _auth = auth;

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        ViewBag.BootstrapDisponible = await _auth.BootstrapDisponibleAsync();
        return View(new LoginViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.BootstrapDisponible = await _auth.BootstrapDisponibleAsync();
            return View(model);
        }
        var contexto = AuditoriaService.Capturar(HttpContext);
        var result = await _auth.AutenticarAsync(model.Usuario, model.Clave, contexto);
        if (!result.Ok)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            ViewBag.BootstrapDisponible = await _auth.BootstrapDisponibleAsync();
            return View(model);
        }
        var identity = new ClaimsIdentity(result.Claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
        if (int.TryParse(identity.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var idUsuario) && idUsuario > 0)
            await _auth.RegistrarSesionAsync("LOGIN_EXITOSO", idUsuario, contexto);
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Bootstrap()
    {
        if (!await _auth.BootstrapDisponibleAsync()) return RedirectToAction(nameof(Index));
        return View(new BootstrapAdminViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Bootstrap(BootstrapAdminViewModel model)
    {
        if (!await _auth.BootstrapDisponibleAsync()) return RedirectToAction(nameof(Index));
        if (!ModelState.IsValid) return View(model);
        try
        {
            await _auth.CrearPrimerAdministradorAsync(model.Usuario, model.Correo, model.Nombres, model.Apellidos, model.Clave, HttpContext.Connection.RemoteIpAddress?.ToString());
            TempData["BootstrapSuccess"] = "Administrador inicial creado. Ya puedes iniciar sesión.";
            return RedirectToAction(nameof(Index));
        }
        catch (SqlException ex) when (ex.Number >= 50000)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
        catch (Exception)
        {
            ModelState.AddModelError(string.Empty, "No se pudo crear el administrador inicial. Verifica la base de datos y el procedimiento de inicialización.");
            return View(model);
        }
    }

    [Authorize]
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> EstadoSesion([FromServices] SesionInactividadService sesiones)
    {
        return RespuestaSesion(await sesiones.ConsultarAsync(User, HttpContext.RequestAborted));
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ActividadSesion([FromServices] SesionInactividadService sesiones)
    {
        return RespuestaSesion(await sesiones.RegistrarActividadAsync(User, HttpContext.RequestAborted));
    }

    private IActionResult RespuestaSesion(EstadoSesionInactividad? estado)
    {
        if (estado is null) return Unauthorized();
        return Json(new { limiteMinutos = estado.LimiteMinutos, avisoSegundos = estado.AvisoSegundos,
            restanteSegundos = estado.RestanteSegundos, ilimitado = estado.LimiteMinutos == 0 });
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var contexto = AuditoriaService.Capturar(HttpContext);
        var idValido = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var idUsuario) && idUsuario > 0;
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        if (idValido)
            await _auth.RegistrarSesionAsync("LOGOUT", idUsuario, contexto);
        return RedirectToAction(nameof(Index));
    }
}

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
        var result = await _auth.AutenticarAsync(model.Usuario, model.Clave);
        if (!result.Ok)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            ViewBag.BootstrapDisponible = await _auth.BootstrapDisponibleAsync();
            return View(model);
        }
        var identity = new ClaimsIdentity(result.Claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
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
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Index));
    }
}

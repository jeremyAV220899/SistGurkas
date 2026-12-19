using System;
using System.Linq;
using System.Security.Claims;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace SistGurkas.Services.Seguridad;

// Estado independiente por sesión autenticada, no por usuario.
// Esta implementación es para una instancia de la aplicación.
public sealed class SesionInactividadService(IMemoryCache cache, IConfiguration config)
{
    private const string ClaimSesion = "sistgurkas_session_id";
    private const string Prefijo = "SistGurkas:Sesion:";
    private sealed class Sesion
    {
        public DateTimeOffset UltimaActividad = DateTimeOffset.UtcNow;
        public bool Revocada;
    }

    private int LimiteMinutos => int.TryParse(config["Seguridad:Sesion:MinutosInactividad"], out var n)
        && n >= 1 && n <= 240 ? n : 30;

    public void Iniciar(ClaimsPrincipal principal)
    {
        if (principal.Identity is not ClaimsIdentity identidad || !identidad.IsAuthenticated)
            throw new InvalidOperationException("No existe identidad autenticada.");
        foreach (var anterior in identidad.FindAll(ClaimSesion).ToList())
            identidad.RemoveClaim(anterior);
        var id = Guid.NewGuid().ToString("N");
        identidad.AddClaim(new Claim(ClaimSesion, id));
        // Mayor que el límite configurable máximo (4 horas). Consultar no renueva la actividad real.
        cache.Set(Prefijo + id, new Sesion(), new MemoryCacheEntryOptions
        {
            SlidingExpiration = TimeSpan.FromHours(8)
        });
    }

    public EstadoSesionInactividad? Consultar(ClaimsPrincipal? principal) => Revisar(principal, false);
    public EstadoSesionInactividad? RegistrarActividad(ClaimsPrincipal? principal) => Revisar(principal, true);

    private EstadoSesionInactividad? Revisar(ClaimsPrincipal? principal, bool actividad)
    {
        var id = principal?.FindFirst(ClaimSesion)?.Value;
        if (principal?.Identity?.IsAuthenticated != true || !Guid.TryParseExact(id, "N", out _))
            return null;
        var key = Prefijo + id;
        if (!cache.TryGetValue<Sesion>(key, out var sesion) || sesion is null)
            return null;
        lock (sesion)
        {
            var ahora = DateTimeOffset.UtcNow;
            var limite = LimiteMinutos;
            var plazo = TimeSpan.FromMinutes(limite);
            if (sesion.Revocada || ahora - sesion.UltimaActividad >= plazo)
            {
                sesion.Revocada = true;
                cache.Remove(key);
                return null;
            }
            if (actividad) sesion.UltimaActividad = ahora;
            var restante = Math.Max(0, (int)Math.Ceiling((plazo - (ahora - sesion.UltimaActividad)).TotalSeconds));
            var aviso = Math.Min(60, limite * 30);
            return new EstadoSesionInactividad(limite, aviso, restante);
        }
    }

    public void Revocar(ClaimsPrincipal? principal)
    {
        var id = principal?.FindFirst(ClaimSesion)?.Value;
        if (!Guid.TryParseExact(id, "N", out _)) return;
        var key = Prefijo + id;
        if (cache.TryGetValue<Sesion>(key, out var sesion) && sesion is not null)
        {
            lock (sesion)
            {
                sesion.Revocada = true;
                cache.Remove(key);
            }
        }
    }
}

public sealed record EstadoSesionInactividad(int LimiteMinutos, int AvisoSegundos, int RestanteSegundos);

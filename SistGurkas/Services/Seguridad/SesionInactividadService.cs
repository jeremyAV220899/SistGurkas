using System;
using System.Linq;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using System.Security.Claims;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace SistGurkas.Services.Seguridad;

// Estado independiente por sesión autenticada, no por usuario.
// Esta implementación es para una instancia de la aplicación.
public sealed class SesionInactividadService(IMemoryCache cache, IConfiguration config, ILogger<SesionInactividadService> logger)
{
    private const string ClaimSesion = "sistgurkas_session_id";
    private const string Prefijo = "SistGurkas:Sesion:";
    private sealed class Sesion
    {
        public DateTimeOffset UltimaActividad = DateTimeOffset.UtcNow;
        public bool Revocada;
    }

    // El servidor consulta la política efectiva y la vigencia de la cuenta, no la cookie ni el cliente.
    private async Task<int?> LeerLimiteAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        if (!int.TryParse(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) || id <= 0
            || string.IsNullOrWhiteSpace(principal.Identity?.Name) || principal.Identity.Name.Length > 80) return null;
        try
        {
            using var c = new SqlConnection(config.GetConnectionString("SistGurkas"));
            await c.OpenAsync(ct);
            using var cmd = c.CreateCommand();
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.CommandText = "dbo.SP_USUARIO_SESION_VALIDAR_CREDENCIAL";
            cmd.Parameters.Add("@IdUsuario", SqlDbType.Int).Value = id;
            cmd.Parameters.Add("@Usuario", SqlDbType.NVarChar, 80).Value = principal.Identity.Name;
            var sello = principal.FindFirst("sistgurkas_credential_stamp")?.Value;
            if (sello is null || sello.Length != 64) return null;
            cmd.Parameters.Add("@Sello", SqlDbType.VarChar, 64).Value = sello;
            var valor = await cmd.ExecuteScalarAsync(ct);
            return valor is int n && (n is 0 or 60 or 90 or 120 or 180) ? n : (int?)null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            // No degradar a una política más permisiva si falla SQL.
            logger.LogError(ex, "No se pudo validar la política individual de sesión.");
            return null;
        }
    }

    public void Iniciar(ClaimsPrincipal principal)
    {
        if (principal.Identity is not ClaimsIdentity identidad || !identidad.IsAuthenticated)
            throw new InvalidOperationException("No existe identidad autenticada.");
        foreach (var anterior in identidad.FindAll(ClaimSesion).ToList())
            identidad.RemoveClaim(anterior);
        var id = Guid.NewGuid().ToString("N");
        identidad.AddClaim(new Claim(ClaimSesion, id));
        // Se conserva la retención de 8 h. Consultar no renueva la actividad real.
        cache.Set(Prefijo + id, new Sesion(), new MemoryCacheEntryOptions
        {
            SlidingExpiration = TimeSpan.FromHours(8)
        });
    }

    public Task<EstadoSesionInactividad?> ConsultarAsync(ClaimsPrincipal? principal, CancellationToken ct = default) => RevisarAsync(principal, false, ct);
    public Task<EstadoSesionInactividad?> RegistrarActividadAsync(ClaimsPrincipal? principal, CancellationToken ct = default) => RevisarAsync(principal, true, ct);

    private async Task<EstadoSesionInactividad?> RevisarAsync(ClaimsPrincipal? principal, bool actividad, CancellationToken ct)
    {
        var id = principal?.FindFirst(ClaimSesion)?.Value;
        if (principal?.Identity?.IsAuthenticated != true || !Guid.TryParseExact(id, "N", out _))
            return null;
        var key = Prefijo + id;
        if (!cache.TryGetValue<Sesion>(key, out var sesion) || sesion is null)
            return null;
        var politica = await LeerLimiteAsync(principal!, ct);
        lock (sesion)
        {
            var ahora = DateTimeOffset.UtcNow;
            if (sesion.Revocada || !politica.HasValue)
            {
                sesion.Revocada = true;
                cache.Remove(key);
                return null;
            }
            var limite = politica.Value;
            var plazo = TimeSpan.FromMinutes(limite);
            if (limite != 0 && ahora - sesion.UltimaActividad >= plazo)
            {
                sesion.Revocada = true;
                cache.Remove(key);
                return null;
            }
            if (actividad) sesion.UltimaActividad = ahora;
            if (limite == 0) return new EstadoSesionInactividad(0, 0, -1);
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

using System;
using System.Collections.Generic;
using System.Data;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace SistGurkas.Services.Seguridad;

// Lectura de permisos efectivos desde SQL; no confía en permisos antiguos de la cookie.
public static class PermisosService
{
    // Una consulta por petición para el filtro MVC y el menú. No usa roles antiguos de cookie.
    private static readonly object ClaveAcceso = new object();
    public const string NotificacionesSeleccion = "RRHH.SELECCION.NOTIFICACIONES.VER";
    public const string PostulantesSeleccion = "RRHH.SELECCION.POSTULANTES.VER";

    public static async Task<AccesoPermisos> LeerAccesoAsync(HttpContext contexto, IConfiguration config, ILogger logger)
    {
        if (contexto.Items.TryGetValue(ClaveAcceso, out var anterior) && anterior is AccesoPermisos guardado)
            return guardado;
        var acceso = new AccesoPermisos();
        var usuario = contexto.User;
        var nombre = usuario.Identity?.Name;
        if (usuario.Identity?.IsAuthenticated == true && !string.IsNullOrWhiteSpace(nombre) && nombre.Length <= 80 &&
            int.TryParse(usuario.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id > 0)
        {
            try
            {
                using var cn = new SqlConnection(config.GetConnectionString("SistGurkas") ?? throw new InvalidOperationException("Falta conexión SistGurkas."));
                await cn.OpenAsync(contexto.RequestAborted);
                using var cmd = cn.CreateCommand();
                cmd.CommandText = @"SELECT DISTINCT u.IdUsuario, r.Codigo, p.Codigo
FROM dbo.T_USUARIO u
LEFT JOIN dbo.T_USUARIO_ROL ur ON ur.IdUsuario=u.IdUsuario
LEFT JOIN dbo.T_ROL r ON r.IdRol=ur.IdRol AND r.Estado=1
LEFT JOIN dbo.T_ROL_PERMISO rp ON rp.IdRol=r.IdRol
LEFT JOIN dbo.T_PERMISO p ON p.IdPermiso=rp.IdPermiso AND p.Estado=1
WHERE u.IdUsuario=@id AND u.Usuario=@nombre AND u.Estado=1 AND u.Bloqueado=0 AND u.DebeCambiarClave=0";
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
                cmd.Parameters.Add("@nombre", SqlDbType.NVarChar, 80).Value = nombre;
                using var rd = await cmd.ExecuteReaderAsync(contexto.RequestAborted);
                while (await rd.ReadAsync(contexto.RequestAborted))
                {
                    acceso.UsuarioValido = true;
                    if (!rd.IsDBNull(1) && string.Equals(rd.GetString(1), "ADMIN_ERP", StringComparison.OrdinalIgnoreCase))
                        acceso.EsAdministrador = true;
                    if (!rd.IsDBNull(2)) acceso.Permisos.Add(rd.GetString(2));
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "No se pudieron consultar los permisos efectivos.");
                acceso = new AccesoPermisos { ErrorConsulta = true };
            }
        }
        contexto.Items[ClaveAcceso] = acceso;
        return acceso;
    }

    public static async Task<HashSet<string>> LeerAsync(SqlConnection cn, SqlTransaction? tx, ClaimsPrincipal usuario, CancellationToken ct = default)
    {
        var resultado = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var nombre = usuario.Identity?.Name;
        if (usuario.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(nombre) || nombre.Length > 80 ||
            !int.TryParse(usuario.FindFirstValue(ClaimTypes.NameIdentifier), out var id) || id <= 0)
            return resultado;
        using var cmd = cn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"SELECT DISTINCT p.Codigo
FROM dbo.T_USUARIO u
JOIN dbo.T_USUARIO_ROL ur ON ur.IdUsuario=u.IdUsuario
JOIN dbo.T_ROL r ON r.IdRol=ur.IdRol AND r.Estado=1
JOIN dbo.T_ROL_PERMISO rp ON rp.IdRol=r.IdRol
JOIN dbo.T_PERMISO p ON p.IdPermiso=rp.IdPermiso AND p.Estado=1
WHERE u.IdUsuario=@id AND u.Usuario=@nombre AND u.Estado=1 AND u.Bloqueado=0 AND u.DebeCambiarClave=0";
        cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
        cmd.Parameters.Add("@nombre", SqlDbType.NVarChar, 80).Value = nombre;
        using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct)) resultado.Add(rd.GetString(0));
        return resultado;
    }

    public static async Task<HashSet<string>> LeerMenuAsync(IConfiguration config, ILogger logger, ClaimsPrincipal usuario, CancellationToken ct = default)
    {
        if (usuario.Identity?.IsAuthenticated != true) return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var cn = new SqlConnection(config.GetConnectionString("SistGurkas") ?? throw new InvalidOperationException("Falta conexión SistGurkas."));
            await cn.OpenAsync(ct);
            return await LeerAsync(cn, null, usuario, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "No se pudieron consultar los permisos del menú.");
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }
}

public sealed class PermisosMenuLog { }

public sealed class AccesoPermisos
{
    public bool UsuarioValido { get; internal set; }
    public bool EsAdministrador { get; internal set; }
    public bool ErrorConsulta { get; internal set; }
    internal HashSet<string> Permisos { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    // ADMIN_ERP tiene acceso de navegación; se conservan validaciones internas de cada módulo.
    public bool Tiene(string codigo) => UsuarioValido && (EsAdministrador || Permisos.Contains(codigo));
}
